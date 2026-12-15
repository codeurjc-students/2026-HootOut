<script setup lang="ts">
  import { getValidationErrors } from '@/services/common/utils'
  import notify from '@/services/notifications/NotificationService'
  import { serverStickersStore } from '@/stores/serverStickers'
  import { ApiError, ValidationError, type ChatServer, type ServerSticker } from '@/types'
  import { computed, reactive, ref, watch } from 'vue'

  defineExpose({
    cleanForm,
  })

  const props = defineProps<{
    server?: ChatServer | undefined
    sticker: ServerSticker | undefined
  }>()

  const emit = defineEmits<{
    (e: 'success', sticker: ServerSticker): void
  }>()

  const stickersStore = serverStickersStore()

  const form = reactive({ name: '' })
  const submitting = ref(false)
  const error = ref('')

  const canSubmit = computed(
    () => !submitting.value && form.name.trim() !== '' && !!props.server?.id?.trim()
  )

  const formErrors = ref(new Map<string, Map<string, string>>())

  watch(
    () => props.sticker,
    () => cleanForm(),
    { immediate: true }
  )

  async function onSubmit() {
    if (!canSubmit.value || !props.server || !props.sticker) return

    error.value = ''
    formErrors.value = new Map()
    submitting.value = true

    try {
      const updatedSticker = await stickersStore.renameSticker(
        props.server.id,
        props.sticker.id,
        form.name.trim()
      )
      notify.success(`Updated sticker ${updatedSticker.name.trim()}`)
      form.name = ''
      emit('success', updatedSticker)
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
    form.name = props.sticker?.name ?? ''
    submitting.value = false
  }
</script>

<template>
  <form class="custom-form" id="update-sticker-form" novalidate @submit.prevent="onSubmit">
    <p v-if="error" class="custom-form-error" role="alert">{{ error }}</p>
    <p class="custom-form-row" :aria-label="props.server?.name">Server: {{ props.server?.name }}</p>

    <div class="custom-form-row">
      <div class="custom-form-label-wrapper">
        <label for="file-input">Sticker</label>
      </div>
      <img
        class="mx-auto h-40 w-40 border-1 object-contain"
        :src="props.sticker?.url"
        alt="sticker"
      />
    </div>

    <div class="custom-form-row">
      <div class="custom-form-label-wrapper">
        <label for="update-sticker-name">Sticker Name *</label>
      </div>
      <div class="custom-form-input-wrapper">
        <input
          id="update-sticker-name"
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

    <button class="button-action" type="submit" :disabled="!canSubmit">Update Sticker</button>
  </form>
</template>
