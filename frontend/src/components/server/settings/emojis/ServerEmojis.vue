<script setup lang="ts">
  import GoBackLink from '@/components/shared/GoBackLink.vue'
  import { usePermissions } from '@/composables/usePermissions'
  import MediaFileService from '@/services/mediaFile/MediaFileService'
  import {
    EMOJI_FILE_ACCEPT,
    MAX_EMOJI_BYTES,
    MAX_EMOJI_NAME_LENGTH,
    MAX_SERVER_EMOJIS,
    emojiFileError,
    emojiNameError,
    suggestEmojiName,
  } from '@/services/serverEmoji/serverEmojiRules'
  import { serverEmojisStore } from '@/stores/serverEmojis'
  import { serverInfoStore } from '@/stores/serverInfo'
  import { ApiError, ServerPermissionType, ValidationError, type ServerEmoji } from '@/types'
  import { storeToRefs } from 'pinia'
  import { computed, nextTick, ref, useTemplateRef, watch } from 'vue'

  const { currentServer } = storeToRefs(serverInfoStore())
  const emojisStore = serverEmojisStore()
  const { hasPermissions } = usePermissions()

  const fileInput = useTemplateRef<HTMLInputElement>('file-input')
  const loading = ref(false)
  const uploading = ref(false)
  const errors = ref<string[]>([])

  // Emoji being renamed
  const editingId = ref<string>()
  const editingName = ref('')
  const renameError = ref<string>()
  const savingRename = ref(false)
  const renameInput = useTemplateRef<HTMLInputElement[]>('rename-input')

  const deletingId = ref<string>()

  const canManage = computed(() => hasPermissions(ServerPermissionType.ManageEmojis))
  const emojis = computed(() =>
    currentServer.value ? emojisStore.getEmojis(currentServer.value.id) : []
  )
  const limitReached = computed(() => emojis.value.length >= MAX_SERVER_EMOJIS)

  watch(
    () => currentServer.value?.id,
    async (serverId) => {
      cancelRename()
      errors.value = []
      if (!serverId) return
      loading.value = true
      try {
        await emojisStore.loadEmojis(serverId, true)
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

  function selectFiles() {
    fileInput.value?.click()
  }

  async function uploadFiles() {
    const input = fileInput.value
    const serverId = currentServer.value?.id
    const files = [...(input?.files ?? [])]
    if (!input || !serverId || files.length == 0) return

    errors.value = []
    uploading.value = true
    try {
      for (const file of files) {
        if (emojisStore.getEmojis(serverId).length >= MAX_SERVER_EMOJIS) {
          errors.value.push(`The server already has ${MAX_SERVER_EMOJIS} emojis.`)
          break
        }
        const fileError = emojiFileError(file)
        if (fileError) {
          errors.value.push(`${file.name}: ${fileError}`)
          continue
        }
        try {
          const uploaded = await MediaFileService.uploadFile(file)
          if (!uploaded) continue
          const takenNames = emojisStore.getEmojis(serverId).map((x) => x.name)
          await emojisStore.createEmoji(
            serverId,
            suggestEmojiName(file.name, takenNames),
            uploaded.id
          )
        } catch (err) {
          errors.value.push(`${file.name}: ${errorMessage(err)}`)
        }
      }
    } finally {
      uploading.value = false
      // Lets the same file be selected again
      input.value = ''
    }
  }

  async function startRename(emoji: ServerEmoji) {
    editingId.value = emoji.id
    editingName.value = emoji.name
    renameError.value = undefined
    await nextTick()
    renameInput.value?.[0]?.select()
  }

  function cancelRename() {
    editingId.value = undefined
    editingName.value = ''
    renameError.value = undefined
  }

  async function saveRename(emoji: ServerEmoji) {
    const serverId = currentServer.value?.id
    if (!serverId || savingRename.value) return
    const name = editingName.value.trim()
    if (name === emoji.name) {
      cancelRename()
      return
    }

    const takenNames = emojis.value.filter((x) => x.id !== emoji.id).map((x) => x.name)
    renameError.value = emojiNameError(name, takenNames)
    if (renameError.value) return

    savingRename.value = true
    try {
      await emojisStore.renameEmoji(serverId, emoji.id, name)
      cancelRename()
    } catch (err) {
      renameError.value = errorMessage(err)
    } finally {
      savingRename.value = false
    }
  }

  async function deleteEmoji(emoji: ServerEmoji) {
    const serverId = currentServer.value?.id
    if (!serverId || deletingId.value) return
    errors.value = []
    deletingId.value = emoji.id
    try {
      await emojisStore.deleteEmoji(serverId, emoji.id)
      if (editingId.value === emoji.id) cancelRename()
    } catch (err) {
      errors.value = [errorMessage(err)]
    } finally {
      deletingId.value = undefined
    }
  }
</script>

<template>
  <div
    class="flex h-full w-full flex-col background-primary p-0 md:border-1 md:background-soft md:p-4"
  >
    <GoBackLink class="p-2 text-sm font-semibold" :to="{ name: 'serverSettings' }">
      Emojis:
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
      <div class="flex items-center gap-4">
        <span id="emoji-count" class="text-sm font-semibold" aria-live="polite">
          {{ emojis.length }} / {{ MAX_SERVER_EMOJIS }}
        </span>
        <button
          v-if="canManage"
          id="upload-emoji-btn"
          class="button-action"
          type="button"
          :disabled="uploading || loading || limitReached"
          @click="selectFiles"
        >
          {{ uploading ? 'Uploading...' : 'Upload Emoji' }}
        </button>
        <input
          v-if="canManage"
          id="emoji-file-input"
          ref="file-input"
          type="file"
          multiple
          hidden
          :accept="EMOJI_FILE_ACCEPT"
          @change="uploadFiles"
        />
      </div>
    </div>

    <div v-if="errors.length" class="auth-error mx-4 mb-4 md:mx-0" role="alert">
      <p v-for="error in errors" :key="error">{{ error }}</p>
    </div>

    <p v-if="loading && emojis.length == 0" class="px-4 md:px-0">Loading emojis...</p>
    <p v-else-if="emojis.length == 0" id="no-emojis" class="px-4 md:px-0">
      This server has no custom emojis yet.
    </p>

    <ul v-else id="server-emojis-list" class="min-h-0 flex-1 overflow-y-auto">
      <li
        v-for="emoji in emojis"
        :key="emoji.id"
        class="server-emoji-row flex flex-wrap items-center gap-4 px-4 py-2 border-bottom-1"
        :data-emoji-id="emoji.id"
      >
        <img
          class="server-emoji-image h-8 w-8 object-contain"
          :src="emoji.url"
          :alt="`:${emoji.name}:`"
          width="32"
          height="32"
          loading="lazy"
        />

        <template v-if="editingId === emoji.id">
          <input
            ref="rename-input"
            v-model="editingName"
            class="emoji-name-input custom-form-text-input max-w-60"
            type="text"
            aria-label="Emoji name"
            :maxlength="MAX_EMOJI_NAME_LENGTH"
            autocomplete="off"
            @keydown.enter.prevent="saveRename(emoji)"
            @keydown.esc.prevent="cancelRename"
          />
          <div class="ml-auto flex gap-2">
            <button
              class="button-action py-1!"
              type="button"
              :disabled="savingRename"
              @click="saveRename(emoji)"
            >
              Save
            </button>
            <button class="button-action py-1!" type="button" @click="cancelRename">Cancel</button>
          </div>
          <p v-if="renameError" class="custom-form-field-error w-full" role="alert">
            {{ renameError }}
          </p>
        </template>

        <template v-else>
          <span class="server-emoji-name font-semibold">:{{ emoji.name }}:</span>
          <div v-if="canManage" class="ml-auto flex gap-2">
            <button
              class="button-action py-1!"
              type="button"
              :aria-label="`Rename ${emoji.name}`"
              @click="startRename(emoji)"
            >
              Rename
            </button>
            <button
              class="button-action py-1!"
              type="button"
              :aria-label="`Delete ${emoji.name}`"
              :disabled="deletingId === emoji.id"
              @click="deleteEmoji(emoji)"
            >
              Delete
            </button>
          </div>
        </template>
      </li>
    </ul>
  </div>
</template>
