<script setup lang="ts">
  import GoBackLink from '@/components/shared/GoBackLink.vue'
  import PaginatedTable from '@/components/shared/table/PaginatedTable.vue'
  import { usePermissions } from '@/composables/usePermissions'
  import {
    MAX_STICKER_BYTES,
    MAX_STICKER_NAME_LENGTH,
    MAX_SERVER_STICKERS,
  } from '@/services/serverSticker/serverStickerRules'
  import { serverStickersStore } from '@/stores/serverStickers'
  import { serverInfoStore } from '@/stores/serverInfo'
  import {
    ApiError,
    ServerPermissionType,
    ValidationError,
    type PageRequest,
    type PageResult,
    type ServerSticker,
  } from '@/types'
  import { storeToRefs } from 'pinia'
  import { computed, ref, useTemplateRef, watch } from 'vue'
  import UpdateServerStickerForm from './UpdateServerStickerForm.vue'
  import Modal from '@/components/shared/modal/Modal.vue'
  import CreateServerStickerForm from './CreateServerStickerForm.vue'
  import notify from '@/services/notifications/NotificationService.ts'

  // A row of the table: the sticker is in data
  type StickerRow = { data: ServerSticker }

  const table = ref<InstanceType<typeof PaginatedTable> | null>(null)
  const createStickerModal = useTemplateRef('create-sticker-form-modal')
  const updateStickerModal = useTemplateRef('update-sticker-form-modal')
  const stickerToUpdate = ref<StickerRow | undefined>()

  const { currentServer } = storeToRefs(serverInfoStore())
  const stickersStore = serverStickersStore()
  const { hasPermissions } = usePermissions()

  const loading = ref(false)
  const errors = ref<string[]>([])

  async function getStickerPage(request: PageRequest): Promise<PageResult<ServerSticker>> {
    // The cursor is the number of the page, as text (PaginatedTable keeps cursors as strings)
    const index = Number(request.next ?? 0)
    const pageSize = 10
    return new Promise((resolve) => {
      const items = stickers.value.slice(index * pageSize, (index + 1) * pageSize)
      const next = stickers.value.length <= (index + 1) * pageSize ? undefined : `${index + 1}`

      const result: PageResult<ServerSticker> = {
        items: items,
        total: stickers.value.length,
        next: next,
        pageSize: 10,
      }
      resolve(result)
    })
  }

  const deletingId = ref<string>()

  const canManage = computed(() => hasPermissions(ServerPermissionType.ManageStickers))
  const stickers = computed(() =>
    currentServer.value ? stickersStore.getStickers(currentServer.value.id) : []
  )

  const limitReached = computed(() => stickers.value.length >= MAX_SERVER_STICKERS)

  async function refreshTable(serverId: string) {
    await stickersStore.loadStickers(serverId, true)
    await table.value?.getFirstPage()
  }

  watch(
    () => currentServer.value?.id,
    async (serverId) => {
      errors.value = []
      if (!serverId) return
      loading.value = true
      try {
        await refreshTable(serverId)
      } catch (err) {
        errors.value = [errorMessage(err)]
      } finally {
        loading.value = false
      }
    },
    { immediate: true }
  )

  function errorMessage(err: unknown): string {
    if (err instanceof ValidationError && err.errors?.length) {
      return err.errors.map((x) => x.errorMessage).join(' ')
    }
    if (err instanceof ApiError && err.status == 403) {
      return 'You need the Manage Stickers permission.'
    }
    if (err instanceof ApiError && err.status < 500) return err.message
    return 'Something went wrong. Please try again.'
  }

  async function deleteSticker(sticker: ServerSticker) {
    const serverId = currentServer.value?.id
    if (!serverId || deletingId.value) return
    errors.value = []
    deletingId.value = sticker.id
    try {
      await stickersStore.deleteSticker(serverId, sticker.id)
      notify.success(`Deleted sticker ${sticker.name.trim()}`)
      await refreshTable(serverId)
    } catch (err) {
      errors.value = [errorMessage(err)]
    } finally {
      deletingId.value = undefined
    }
  }

  function openUpdateStickerModal(row: StickerRow) {
    stickerToUpdate.value = row
    updateStickerModal.value?.open()
  }

  function updateStickerModalClosed() {
    stickerToUpdate.value = undefined
    updateStickerModal.value?.close()
  }

  // The store already has the new name: the page is drawn again from it (name, alt and tooltip)
  async function onUpdatedStickerSuccess() {
    updateStickerModalClosed()
    await table.value?.refresh()
  }

  function openCreateStickerModal() {
    createStickerModal.value?.open()
  }

  async function onCreateStickerSuccess() {
    await refreshTable(currentServer.value!.id)
    createStickerModalClose()
  }

  function createStickerModalClose() {
    createStickerModal.value?.close()
  }
</script>

<template>
  <div
    class="flex h-full w-full flex-col background-primary p-0 md:border-1 md:background-soft md:p-4"
  >
    <GoBackLink class="p-2 text-sm font-semibold border-top-1" :to="{ name: 'serverSettings' }">
      Stickers: {{ currentServer?.name }}
    </GoBackLink>
    <h1 class="mb-2 hidden text-2xl md:block">Stickers:</h1>

    <div class="flex flex-wrap items-center justify-between gap-4 px-4 pb-4 md:px-0">
      <div class="text-sm">
        <p>Upload custom stickers that only the members of this server can send.</p>
        <p class="opacity-75">
          PNG, GIF, WEBP or JPEG, up to {{ MAX_STICKER_BYTES / 1024 }} KB. Names have up to
          {{ MAX_STICKER_NAME_LENGTH }} characters.
        </p>
      </div>
    </div>

    <div v-if="errors.length" class="custom-form-error mx-4 mb-4 md:mx-0" role="alert">
      <p v-for="error in errors" :key="error">{{ error }}</p>
    </div>

    <p v-if="loading && stickers.length == 0" class="px-4 md:px-0">Loading stickers...</p>
    <p v-else-if="stickers.length == 0" id="no-stickers" class="px-4 md:px-0">
      This server has no custom stickers yet.
    </p>

    <div class="h-[70%] max-h-[80%] md:h-[80%]">
      <PaginatedTable
        :headers="[
          { key: 'sticker', name: 'Sticker', canSort: false },
          { key: 'name', name: 'Name', canSort: false },
        ]"
        :query-function="getStickerPage"
        :has-actions="true"
        ref="table"
      >
        <template v-slot:cell-sticker="{ row }">
          <span class="inline-flex items-center gap-2" v-tooltip:bottom="row.data.name"
            ><img
              class="server-sticker-image h-20 w-20 object-contain"
              :src="row.data.url"
              :alt="row.data.name"
              width="80"
              height="80"
              loading="lazy"
            />
          </span>
        </template>
        <template v-slot:actions="{ row }">
          <div class="flex justify-center gap-2">
            <button
              v-if="canManage"
              class="button-action py-1!"
              :aria-label="`Edit ${row.data.name}`"
              @click="openUpdateStickerModal(row)"
            >
              Edit
            </button>
            <button
              v-if="canManage"
              class="button-action py-1!"
              :aria-label="`Delete ${row.data.name}`"
              :disabled="deletingId === row.data.id"
              @click="async () => await deleteSticker(row.data)"
            >
              Delete
            </button>
          </div>
        </template>
      </PaginatedTable>
      <Modal title="Edit Sticker" ref="update-sticker-form-modal" @close="updateStickerModalClosed">
        <template v-slot:body>
          <UpdateServerStickerForm
            :server="currentServer"
            :sticker="stickerToUpdate?.data"
            @success="onUpdatedStickerSuccess"
          />
        </template>
      </Modal>
      <div class="m-4 flex justify-end" v-if="canManage && !limitReached">
        <button class="button-action" @click="openCreateStickerModal">
          <span>Upload Sticker: </span>
          <span id="sticker-count" class="text-sm font-semibold" aria-live="polite">
            {{ stickers.length }} / {{ MAX_SERVER_STICKERS }}
          </span>
        </button>
        <Modal title="Upload Sticker" ref="create-sticker-form-modal">
          <template v-slot:body>
            <CreateServerStickerForm :server="currentServer" @success="onCreateStickerSuccess" />
          </template>
        </Modal>
      </div>
    </div>
  </div>
</template>
