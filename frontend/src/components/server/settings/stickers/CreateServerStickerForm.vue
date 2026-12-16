<script setup lang="ts">
  import { getValidationErrors } from '@/services/common/utils'
  import MediaFileService from '@/services/mediaFile/MediaFileService'
  import notify from '@/services/notifications/NotificationService'
  import {
    STICKER_FILE_ACCEPT,
    stickerFileError,
    suggestStickerName,
  } from '@/services/serverSticker/serverStickerRules'
  import { serverStickersStore } from '@/stores/serverStickers'
  import {
    ApiError,
    ValidationError,
    type ChatServer,
    type ServerSticker,
    type UploadFileResponse,
  } from '@/types'
  import { computed, reactive, ref } from 'vue'

  defineExpose({
    cleanForm,
  })

  const props = defineProps<{
    server?: ChatServer | undefined
  }>()

  const emit = defineEmits<{
    (e: 'success', sticker: ServerSticker): void
  }>()

  const fileInput = ref<HTMLInputElement>()

  const stickersStore = serverStickersStore()

  const form = reactive({ name: '', mediaFileId: '' })
  const submitting = ref(false)
  const error = ref('')

  const stickerPicture = ref<UploadFileResponse | undefined>()
  const uploading = ref<boolean>()

  const canSubmit = computed(
    () =>
      !submitting.value &&
      !uploading.value &&
      form.name.trim() !== '' &&
      form.mediaFileId.trim() !== '' &&
      !!props.server?.id?.trim()
  )

  const formErrors = ref(new Map<string, Map<string, string>>())

  async function onSubmit() {
    if (!canSubmit.value || !props.server) return

    error.value = ''
    formErrors.value = new Map()
    submitting.value = true

    try {
      const newSticker = await stickersStore.createSticker(
        props.server!.id,
        form.name.trim(),
        form.mediaFileId
      )
      notify.success(`Uploaded sticker ${newSticker.name.trim()}`)
      cleanForm()
      emit('success', newSticker)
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
      return 'You need the Manage Stickers permission.'
    }
    if (err instanceof ApiError && err.status < 500) return err.message
    return 'Something went wrong. Please try again.'
  }

  function cleanForm() {
    error.value = ''
    formErrors.value = new Map()
    form.name = ''
    form.mediaFileId = ''
    submitting.value = false
    stickerPicture.value = undefined
  }

  function setFileError(message: string) {
    formErrors.value.set('MediaFileId', new Map([['error', message]]))
    stickerPicture.value = undefined
    form.mediaFileId = ''
  }

  async function uploadFile() {
    const input = fileInput.value
    const file = input?.files?.item(0)
    if (!input || !file) return
    formErrors.value.delete('MediaFileId')

    const fileError = stickerFileError(file)
    if (fileError) {
      setFileError(fileError)
      input.value = ''
      return
    }

    uploading.value = true
    try {
      const response = await MediaFileService.uploadFile(file)
      if (response) {
        stickerPicture.value = response
        form.mediaFileId = response.id
        // Without a name yet, the one of the file (e.g. "party_owl.png" -> "party owl")
        if (!form.name.trim()) form.name = suggestStickerName(file.name)
      }
    } catch (err) {
      setFileError(errorMessage(err))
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
  <form class="custom-form" id="create-sticker-form" novalidate @submit.prevent="onSubmit">
    <p v-if="error" class="custom-form-error" role="alert">{{ error }}</p>
    <p class="custom-form-row" :aria-label="props.server?.name">Server: {{ props.server?.name }}</p>

    <div class="custom-form-row">
      <div class="custom-form-label-wrapper">
        <label for="file-input">Sticker</label>
      </div>

      <div class="pointer mx-auto h-40 w-40" @click="selectFile">
        <img
          v-if="form.mediaFileId"
          class="mx-auto h-40 w-40 border-1 object-contain"
          :src="stickerPicture?.url"
          alt="sticker"
        />
        <div v-else class="flex h-full justify-center self-center rounded-full border-1">
          <span
            class="server-btn-text material-symbols-sharp inline-block self-center text-center text-8xl!"
          >
            sticker_add
          </span>
        </div>
      </div>
      <input
        id="file-input"
        ref="fileInput"
        type="file"
        :accept="STICKER_FILE_ACCEPT"
        hidden
        @change="uploadFile"
      />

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
        <label for="create-sticker-name">Sticker Name *</label>
      </div>
      <div class="custom-form-input-wrapper">
        <input
          id="create-sticker-name"
          class="custom-form-text-input"
          v-model="form.name"
          type="text"
          required
          placeholder="Sticker name"
          minlength="2"
          maxlength="30"
          autocomplete="off"
        />
      </div>

      <p v-for="err in formErrors.get('Name')?.values()" :key="err" class="custom-form-error mt-4">
        {{ err }}
      </p>
    </div>

    <button class="button-action" type="submit" :disabled="!canSubmit">Upload Sticker</button>
  </form>
</template>
