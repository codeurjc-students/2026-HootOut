<script lang="ts" setup>
  import ChatServerService from '@/services/chatServer/ChatServerService'
  import { getValidationErrors, isValidPicture } from '@/services/common/utils'
  import MediaFileService from '@/services/mediaFile/MediaFileService'
  import { ApiError, ValidationError, type ChatServer, type UploadFileResponse } from '@/types'
  import { computed, reactive, ref } from 'vue'
  import RoundedProfilePicture from '../shared/filePreview/RoundedProfilePicture.vue'
  import notify from '@/services/notifications/NotificationService.ts'

  defineExpose({
    cleanForm,
  })

  const emit = defineEmits<{
    (e: 'success', server: ChatServer): void
  }>()

  const form = reactive({ name: '', description: '', profilePictureId: '' })
  const submitting = ref(false)
  const error = ref('')

  const canSubmit = computed(() => !submitting.value && form.name.trim() !== '')
  const fileInput = ref<HTMLInputElement>()
  const uploading = ref(false)
  const profilePicture = ref<UploadFileResponse | undefined>()

  const formErrors = ref(new Map<string, Map<string, string>>())

  const serverFirsLetter = computed(() => form.name?.at(0) ?? 'S')

  async function onSubmit() {
    if (!canSubmit.value) return

    error.value = ''
    formErrors.value = new Map()
    submitting.value = true

    try {
      const newServer = await ChatServerService.createNewServer({
        name: form.name,
        description: form.description,
        profilePictureId: form.profilePictureId.length > 0 ? form.profilePictureId : undefined,
      })
      notify.success(`Created server ${newServer.name.trim()}`)
      cleanForm()
      emit('success', newServer)
    } catch (err) {
      error.value =
        err instanceof ApiError && err.status < 500
          ? err.message
          : 'Something went wrong. Please try again.'

      if (err instanceof ValidationError && err.status == 400) {
        error.value = 'Please review the form.'
        formErrors.value = getValidationErrors(err)
      }
    } finally {
      submitting.value = false
    }
  }

  async function uploadFile() {
    const input = fileInput.value
    const file = input?.files?.item(0)
    if (!input || !file) return
    formErrors.value.delete('ProfilePicture')
    uploading.value = true
    try {
      const response = await MediaFileService.uploadFile(file)
      if (response) {
        if (!isValidPicture(response.contentType)) {
          const err = new Map<string, string>()
          err.set('error', 'This file type is not valid for the server profile picture')
          formErrors.value.set('ProfilePicture', err)
        } else {
          profilePicture.value = response
          form.profilePictureId = response.id
        }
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

  async function cleanForm() {
    formErrors.value = new Map()
    error.value = ''
    form.name = ''
    form.description = ''
    submitting.value = false
    profilePicture.value = undefined
  }
</script>

<template>
  <form class="custom-form" id="create-server-form" novalidate @submit.prevent="onSubmit">
    <p v-if="error" class="custom-form-error" role="alert">{{ error }}</p>

    <div class="custom-form-row">
      <div class="custom-form-label-wrapper">
        <label for="file-input">Profile Picture</label>
      </div>
      <RoundedProfilePicture
        class="pointer mx-auto h-40 w-40 text-[3rem]!"
        :img-url="profilePicture?.url"
        :alt="serverFirsLetter"
        @click="selectFile"
      ></RoundedProfilePicture>

      <input id="file-input" ref="fileInput" type="file" hidden @change="uploadFile" />
    </div>

    <p
      v-for="err in formErrors.get('ProfilePicture')?.values()"
      :key="err"
      class="custom-form-error mt-4"
    >
      {{ err }}
    </p>

    <div class="custom-form-row">
      <div class="custom-form-label-wrapper">
        <label for="server-name">Server Name *</label>
      </div>
      <div class="custom-form-input-wrapper">
        <input
          id="server-name"
          class="custom-form-text-input"
          v-model="form.name"
          type="text"
          required
          placeholder="Server name"
          minlength="5"
          maxlength="50"
          autocomplete="off"
        />
      </div>

      <p v-for="err in formErrors.get('Name')?.values()" :key="err" class="custom-form-error">
        {{ err }}
      </p>
    </div>
    <div class="custom-form-row">
      <div class="custom-form-label-wrapper">
        <label for="server-description">Server Description</label>
      </div>
      <div class="custom-form-input-wrapper">
        <input
          id="server-description"
          class="custom-form-text-input"
          type="text"
          v-model="form.description"
          placeholder="Short description of the server"
          maxlength="200"
          autocomplete="off"
        />
      </div>

      <p
        v-for="err in formErrors.get('Description')?.values()"
        :key="err"
        class="custom-form-error"
      >
        {{ err }}
      </p>
    </div>

    <button class="button-action" type="submit" :disabled="submitting || !form.name">
      Create Server
    </button>
  </form>
</template>
