<script setup lang="ts">
  import { getValidationErrors, isValidPicture } from '@/services/common/utils'
  import { emojiImageFile } from '@/services/emoji/EmojiAssets'
  import MediaFileService from '@/services/mediaFile/MediaFileService'
  import { emojiFileError, MAX_EMOJI_BYTES } from '@/services/serverEmoji/serverEmojiRules'
  import { serverEmojisStore } from '@/stores/serverEmojis'
  import {
    ApiError,
    ValidationError,
    type ChatServer,
    type ServerEmoji,
    type UploadFileResponse,
  } from '@/types'
  import { computed, reactive, ref, watch } from 'vue'

  defineExpose({
    cleanForm,
  })

  const props = defineProps<{
    server?: ChatServer | undefined
  }>()

  const emit = defineEmits<{
    (e: 'success', emoji: ServerEmoji): void
  }>()

  const fileInput = ref<HTMLInputElement>()

  const emojisStore = serverEmojisStore()

  const form = reactive({ name: '', mediaFileId: '' })
  const submitting = ref(false)
  const error = ref('')

  const emojiPicture = ref<UploadFileResponse | undefined>()
  const uploading = ref<boolean>()

  const canSubmit = computed(
    () =>
      !submitting.value &&
      form.name.trim() !== '' &&
      form.mediaFileId.trim() !== '' &&
      !!props.server?.id?.trim()
  )

  const formErrors = ref(new Map<string, Map<string, string>>())

  const emojis = computed(() => (props.server ? emojisStore.getEmojis(props.server.id) : []))

  async function onSubmit() {
    if (!canSubmit.value || !props.server) return

    error.value = ''
    formErrors.value = new Map()
    submitting.value = true

    try {
      const newEmoji = await emojisStore.createEmoji(props.server!.id, form.name, form.mediaFileId)
      cleanForm()
      emit('success', newEmoji)
    } catch (err) {
      error.value = errorMessage(err)
    } finally {
      submitting.value = false
    }
  }

  function errorMessage(err: unknown): string {
    if (err instanceof ValidationError && err.errors?.length) {
      formErrors.value = getValidationErrors(err)
      return 'Please review the form.'
    }
    if (err instanceof ApiError && err.status == 403) {
      return 'You need the Manage Emojis permission.'
    }
    if (err instanceof ApiError && err.status < 500) return err.message
    return 'Something went wrong. Please try again.'
  }

  function cleanForm() {
    error.value = ''
    formErrors.value = new Map()
    form.name = ''
    submitting.value = false
    emojiPicture.value = undefined
  }

  async function uploadFile() {
    const input = fileInput.value
    const file = input?.files?.item(0)
    if (!input || !file) return
    formErrors.value.delete('MediaFileId')
    uploading.value = true

    const fileError = emojiFileError(file)
    if (fileError) {
      const err = new Map<string, string>()
      err.set('error', fileError)
      formErrors.value.set('MediaFileId', err)
      emojiPicture.value = undefined
      form.mediaFileId = ''
      return
    }

    try {
      const response = await MediaFileService.uploadFile(file)
      if (response) {
        emojiPicture.value = response
        form.mediaFileId = response.id
      }
    } catch (err) {
      // TODO: show the error to the user
    } finally {
      uploading.value = false
      // Lets the same file be selected again
      input.value = ''
    }
  }

  function selectFile() {
    fileInput.value?.click()
  }
</script>

<template>
  <form class="custom-form" id="create-emoji-form" novalidate @submit.prevent="onSubmit">
    <p v-if="error" class="custom-form-error" role="alert">{{ error }}</p>
    <p class="custom-form-row" :aria-label="props.server?.name">Server: {{ props.server?.name }}</p>

    <div class="custom-form-row">
      <div class="custom-form-label-wrapper">
        <label for="file-input">Emoji</label>
      </div>

      <div class="pointer mx-auto h-40 w-40" @click="selectFile">
        <img
          v-if="form.mediaFileId"
          class="mx-auto h-40 w-40 border-1 object-cover"
          :src="emojiPicture?.url"
          alt="emoji"
        />
        <div v-else class="flex h-full justify-center self-center rounded-full border-1">
          <span
            class="server-btn-text material-symbols-sharp inline-block self-center text-center text-8xl!"
          >
            add_reaction
          </span>
        </div>
      </div>
      <input id="file-input" ref="fileInput" type="file" hidden @change="uploadFile" />

      <p
        v-for="err in formErrors.get('MediaFileId')?.values()"
        :key="err"
        class="custom-form-error mt-4"
      >
        {{ err }}
      </p>
    </div>

    <div class="custom-form-row">
      <div class="custom-form-label-wrapper">
        <label for="create-emoji-name">Emoji Name *</label>
      </div>
      <div class="custom-form-input-wrapper">
        <input
          id="create-emoji-name"
          class="custom-form-text-input"
          v-model="form.name"
          type="text"
          required
          placeholder="Emoji name"
          minlength="2"
          maxlength="32"
          autocomplete="off"
        />
      </div>

      <p v-for="err in formErrors.get('Name')?.values()" :key="err" class="custom-form-error mt-4">
        {{ err }}
      </p>
    </div>

    <button class="button-action" type="submit" :disabled="!canSubmit">Upload Emoji</button>
  </form>
</template>
