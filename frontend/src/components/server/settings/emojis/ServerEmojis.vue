<script setup lang="ts">
  import GoBackLink from '@/components/shared/GoBackLink.vue'
  import PaginatedTable from '@/components/shared/table/PaginatedTable.vue'
  import { usePermissions } from '@/composables/usePermissions'
  import {
    MAX_EMOJI_BYTES,
    MAX_EMOJI_NAME_LENGTH,
    MAX_SERVER_EMOJIS,
  } from '@/services/serverEmoji/serverEmojiRules'
  import { serverEmojisStore } from '@/stores/serverEmojis'
  import { serverInfoStore } from '@/stores/serverInfo'
  import {
    ApiError,
    ServerPermissionType,
    ValidationError,
    type PageRequest,
    type PageResult,
    type ServerEmoji,
  } from '@/types'
  import { storeToRefs } from 'pinia'
  import { computed, ref, useTemplateRef, watch } from 'vue'
  import UpdateServerEmojiForm from './UpdateServerEmojiForm.vue'
  import Modal from '@/components/shared/modal/Modal.vue'
  import CreateServerEmojiForm from './CreateServerEmojiForm.vue'
  import notify from '@/services/notifications/NotificationService.ts'

  // A row of the table: the emoji is in data
  type EmojiRow = { data: ServerEmoji }

  const table = ref<InstanceType<typeof PaginatedTable> | null>(null)
  const createEmojiModal = useTemplateRef('create-emoji-form-modal')
  const updateEmojiModal = useTemplateRef('update-emoji-form-modal')
  const emojiToUpdate = ref<EmojiRow | undefined>()

  const { currentServer } = storeToRefs(serverInfoStore())
  const emojisStore = serverEmojisStore()
  const { hasPermissions } = usePermissions()

  const loading = ref(false)
  const errors = ref<string[]>([])

  async function getEmojiPage(request: PageRequest): Promise<PageResult<ServerEmoji>> {
    // The cursor is the number of the page, as text (PaginatedTable keeps cursors as strings)
    const index = Number(request.next ?? 0)
    const pageSize = 10
    return new Promise((resolve) => {
      const items = emojis.value.slice(index * pageSize, (index + 1) * pageSize)
      const next = emojis.value.length <= (index + 1) * pageSize ? undefined : `${index + 1}`

      const result: PageResult<ServerEmoji> = {
        items: items,
        total: emojis.value.length,
        next: next,
        pageSize: 10,
      }
      resolve(result)
    })
  }

  const deletingId = ref<string>()

  const canManage = computed(() => hasPermissions(ServerPermissionType.ManageEmojis))
  const emojis = computed(() =>
    currentServer.value ? emojisStore.getEmojis(currentServer.value.id) : []
  )

  const limitReached = computed(() => emojis.value.length >= MAX_SERVER_EMOJIS)

  async function refreshTable(serverId: string) {
    await emojisStore.loadEmojis(serverId, true)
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
      return 'You need the Manage Emojis permission.'
    }
    if (err instanceof ApiError && err.status < 500) return err.message
    return 'Something went wrong. Please try again.'
  }

  async function deleteEmoji(emoji: ServerEmoji) {
    const serverId = currentServer.value?.id
    if (!serverId || deletingId.value) return
    errors.value = []
    deletingId.value = emoji.id
    try {
      await emojisStore.deleteEmoji(serverId, emoji.id)
      notify.success(`Deleted emoji ${emoji.name.trim()}`)
      await refreshTable(serverId)
    } catch (err) {
      errors.value = [errorMessage(err)]
    } finally {
      deletingId.value = undefined
    }
  }

  function openUpdateEmojiModal(row: EmojiRow) {
    emojiToUpdate.value = row
    updateEmojiModal.value?.open()
  }

  function updateEmojiModalClosed() {
    emojiToUpdate.value = undefined
    updateEmojiModal.value?.close()
  }

  // The store already has the new name: the page is drawn again from it (name, alt and tooltip)
  async function onUpdatedEmojiSuccess() {
    updateEmojiModalClosed()
    await table.value?.refresh()
  }

  function openCreateEmojiModal() {
    createEmojiModal.value?.open()
  }

  async function onCreateEmojiSuccess() {
    await refreshTable(currentServer.value!.id)
    createEmojiModalClose()
  }

  function createEmojiModalClose() {
    createEmojiModal.value?.close()
  }
</script>

<template>
  <div
    class="flex h-full w-full flex-col background-primary p-0 md:border-1 md:background-soft md:p-4"
  >
    <GoBackLink class="p-2 text-sm font-semibold border-top-1" :to="{ name: 'serverSettings' }">
      Emojis: {{ currentServer?.name }}
    </GoBackLink>
    <h1 class="mb-2 hidden text-2xl md:block">Emojis:</h1>

    <div class="flex flex-wrap items-center justify-between gap-4 px-4 pb-4 md:px-0">
      <div class="text-sm">
        <p>Upload custom emojis that only the members of this server can use.</p>
        <p class="opacity-75">
          PNG, GIF, WEBP or JPEG, up to {{ MAX_EMOJI_BYTES / 1024 }} KB. Names have up to
          {{ MAX_EMOJI_NAME_LENGTH }} letters, numbers or underscores.
        </p>
      </div>
    </div>

    <div v-if="errors.length" class="custom-form-error mx-4 mb-4 md:mx-0" role="alert">
      <p v-for="error in errors" :key="error">{{ error }}</p>
    </div>

    <p v-if="loading && emojis.length == 0" class="px-4 md:px-0">Loading emojis...</p>
    <p v-else-if="emojis.length == 0" id="no-emojis" class="px-4 md:px-0">
      This server has no custom emojis yet.
    </p>

    <div class="h-[70%] max-h-[80%] md:h-[80%]">
      <PaginatedTable
        :headers="[
          { key: 'emoji', name: 'Emoji', canSort: false },
          { key: 'name', name: 'Name', canSort: false },
        ]"
        :query-function="getEmojiPage"
        :has-actions="true"
        ref="table"
      >
        <template v-slot:cell-emoji="{ row }">
          <span class="inline-flex items-center gap-2" v-tooltip:bottom="`:${row.data.name}:`"
            ><img
              class="server-emoji-image h-12 w-12 object-contain"
              :src="row.data.url"
              :alt="`:${row.data.name}:`"
              width="64"
              height="64"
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
              @click="openUpdateEmojiModal(row)"
            >
              Edit
            </button>
            <button
              v-if="canManage"
              class="button-action py-1!"
              :aria-label="`Delete ${row.data.name}`"
              :disabled="deletingId === row.data.id"
              @click="async () => await deleteEmoji(row.data)"
            >
              Delete
            </button>
          </div>
        </template>
      </PaginatedTable>
      <Modal title="Edit Emoji" ref="update-emoji-form-modal" @close="updateEmojiModalClosed">
        <template v-slot:body>
          <UpdateServerEmojiForm
            :server="currentServer"
            :emoji="emojiToUpdate?.data"
            @success="onUpdatedEmojiSuccess"
          />
        </template>
      </Modal>
      <div class="m-4 flex justify-end" v-if="canManage && !limitReached">
        <button class="button-action" @click="openCreateEmojiModal">
          <span>Upload Emoji: </span>
          <span id="emoji-count" class="text-sm font-semibold" aria-live="polite">
            {{ emojis.length }} / {{ MAX_SERVER_EMOJIS }}
          </span>
        </button>
        <Modal title="Upload Emoji" ref="create-emoji-form-modal">
          <template v-slot:body>
            <CreateServerEmojiForm :server="currentServer" @success="onCreateEmojiSuccess" />
          </template>
        </Modal>
      </div>
    </div>
  </div>
</template>
