<script setup lang="ts">
  import RoundedProfilePicture from '@/components/shared/filePreview/RoundedProfilePicture.vue'
  import GoBackLink from '@/components/shared/GoBackLink.vue'
  import { usePermissions } from '@/composables/usePermissions'
  import ChatServerService from '@/services/chatServer/ChatServerService'
  import { dateTimeMapper, getValidationErrors, isValidPicture } from '@/services/common/utils'
  import MediaFileService from '@/services/mediaFile/MediaFileService'
  import notify from '@/services/notifications/NotificationService'
  import { serverInfoStore } from '@/stores/serverInfo'
  import { ApiError, ServerPermissionType, ValidationError, type UploadFileResponse } from '@/types'
  import { storeToRefs } from 'pinia'
  import { computed, reactive, ref, watch } from 'vue'

  const serverInfo = serverInfoStore()
  const { currentServer } = storeToRefs(serverInfo)
  const { hasPermissions } = usePermissions()

  const canModify = computed(() => hasPermissions(ServerPermissionType.ModifyServer))

  const form = reactive({ name: '', profilePictureId: '' })
  const submitting = ref(false)
  const uploading = ref(false)
  const error = ref('')
  const formErrors = ref(new Map<string, Map<string, string>>())

  const fileInput = ref<HTMLInputElement>()
  // Picture uploaded but not saved yet
  const profilePicture = ref<UploadFileResponse | undefined>()

  const pictureUrl = computed(
    () => profilePicture.value?.url ?? currentServer.value?.profilePicture?.url
  )
  const initial = computed(() =>
    (form.name || currentServer.value?.name || '').charAt(0).toUpperCase()
  )

  const nameChanged = computed(() => form.name.trim() !== (currentServer.value?.name ?? ''))
  const hasChanges = computed(() => nameChanged.value || !!form.profilePictureId)
  const canSubmit = computed(
    () => !submitting.value && !uploading.value && hasChanges.value && form.name.trim() !== ''
  )

  // Another server (or the same one, changed somewhere else): start again from its values
  watch(
    () => currentServer.value?.id,
    () => cleanForm(),
    { immediate: true }
  )

  async function onSubmit() {
    const server = currentServer.value
    if (!canSubmit.value || !server) return

    error.value = ''
    formErrors.value = new Map()
    submitting.value = true

    try {
      const updated = await ChatServerService.updateChatServer(server.id, {
        name: form.name.trim(),
        profilePictureId: form.profilePictureId || undefined,
      })
      serverInfo.updateServerProfile(updated)
      notify.success(`Updated server ${form.name.trim()}`)
      cleanForm()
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
    formErrors.value.delete('ProfilePictureId')
    uploading.value = true
    try {
      const response = await MediaFileService.uploadFile(file)
      if (response) {
        if (!isValidPicture(response.contentType)) {
          const err = new Map<string, string>()
          err.set('error', 'This file type is not valid for the server profile picture')
          formErrors.value.set('ProfilePictureId', err)
        } else {
          profilePicture.value = response
          form.profilePictureId = response.id
        }
      }
    } catch {
      const message = new Map<string, string>()
      message.set('error', 'The picture could not be uploaded. Please try again.')
      formErrors.value.set('ProfilePictureId', message)
    } finally {
      uploading.value = false
      // Lets the same file be selected again
      input.value = ''
    }
  }

  function selectFile() {
    if (!canModify.value || submitting.value) return
    fileInput.value?.click()
  }

  function cleanForm() {
    form.name = currentServer.value?.name ?? ''
    form.profilePictureId = ''
    profilePicture.value = undefined
    formErrors.value = new Map()
    error.value = ''
  }
</script>

<template>
  <div class="flex h-full w-full flex-col background-primary p-0 md:border-1 md:p-4">
    <GoBackLink class="p-2 text-sm font-semibold border-top-1" :to="{ name: 'serverSettings' }">
      Server Settings: {{ currentServer?.name }}
    </GoBackLink>
    <h1 class="hidden text-2xl md:block">Server Settings:</h1>

    <!-- With ModifyServer: the name and the picture can be changed -->
    <form
      v-if="currentServer && canModify"
      id="server-profile-form"
      class="flex flex-col px-4 text-lg md:p-0 xl:max-w-[720px]"
      novalidate
      @submit.prevent="onSubmit"
    >
      <p v-if="error" class="custom-form-error" role="alert">{{ error }}</p>

      <div class="flex flex-col py-2 border-bottom-1">
        <div class="font-semibold">Server Profile Picture:</div>
        <RoundedProfilePicture
          class="pointer m-4 h-40 w-40 text-[3rem]! max-sm:mx-auto"
          :img-url="pictureUrl"
          :alt="initial"
          v-tooltip:right="currentServer.name"
          @click="selectFile"
        ></RoundedProfilePicture>

        <button
          type="button"
          class="pointer button-action py-1! md:w-fit"
          id="change-server-picture"
          :disabled="uploading || submitting"
          @click="selectFile"
        >
          {{ uploading ? 'Uploading...' : 'Change Profile picture' }}
        </button>
        <input
          id="server-picture-input"
          ref="fileInput"
          type="file"
          accept="image/png,image/jpeg,image/webp,image/tiff,image/bmp"
          hidden
          @change="uploadFile"
        />
        <p
          v-for="err in formErrors.get('ProfilePictureId')?.values()"
          :key="err"
          class="custom-form-error"
        >
          {{ err }}
        </p>
      </div>

      <div class="py-2 border-bottom-1">
        <label for="server-name" class="font-semibold">Server Name: *</label>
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
            :disabled="submitting"
          />
        </div>
        <p v-for="err in formErrors.get('Name')?.values()" :key="err" class="custom-form-error">
          {{ err }}
        </p>
      </div>

      <div class="py-2 border-bottom-1">
        <div class="font-semibold">Server Description:</div>
        <div>{{ currentServer.description || 'No description' }}</div>
      </div>
      <div class="py-2 border-bottom-1" v-if="currentServer.createdAt">
        <div class="font-semibold">Server Created:</div>
        <div>{{ dateTimeMapper(currentServer.createdAt) }}</div>
      </div>

      <div class="flex flex-col md:flex-row md:gap-4" v-if="hasChanges">
        <button
          class="button-action button-action-success mt-4 md:w-fit"
          type="submit"
          :disabled="!canSubmit"
        >
          Update Server
        </button>

        <button
          class="button-action button-action-danger mt-4 md:w-fit"
          type="button"
          :disabled="submitting"
          @click="cleanForm"
        >
          Revert Changes
        </button>
      </div>
    </form>

    <!-- Without ModifyServer: read only -->
    <div class="flex flex-col p-2 text-lg md:p-4" v-else-if="currentServer">
      <div class="py-2 border-bottom-1">
        <div class="font-semibold">Server Profile Picture:</div>
        <RoundedProfilePicture
          class="pointer m-4 h-40 w-40 text-[3rem]!"
          :img-url="currentServer.profilePicture?.url"
          :alt="currentServer.name.charAt(0).toUpperCase()"
          v-tooltip:right="currentServer.name"
        ></RoundedProfilePicture>
      </div>
      <div class="py-2 border-bottom-1">
        <div class="font-semibold">Server Name:</div>
        <div>{{ currentServer.name }}</div>
      </div>
      <div class="py-2 border-bottom-1">
        <div class="font-semibold">Server Description:</div>
        <div>{{ currentServer.description || 'No description' }}</div>
      </div>
      <div class="py-2 border-bottom-1" v-if="currentServer.createdAt">
        <div class="font-semibold">Server Created:</div>
        <div>{{ dateTimeMapper(currentServer.createdAt) }}</div>
      </div>
    </div>
  </div>
</template>
