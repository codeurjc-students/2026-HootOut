<script setup lang="ts">
  import { getValidationErrors } from '@/services/common/utils'
  import notify from '@/services/notifications/NotificationService'
  import { serverEmojisStore } from '@/stores/serverEmojis'
  import { ApiError, ValidationError, type ChatServer, type ServerEmoji } from '@/types'
  import { computed, reactive, ref, watch } from 'vue'

  defineExpose({
    cleanForm,
  })

  const props = defineProps<{
    server?: ChatServer | undefined
    emoji: ServerEmoji | undefined
  }>()

  const emit = defineEmits<{
    (e: 'success', emoji: ServerEmoji): void
  }>()

  const emojisStore = serverEmojisStore()

  const form = reactive({ name: '' })
  const submitting = ref(false)
  const error = ref('')

  const canSubmit = computed(
    () => !submitting.value && form.name.trim() !== '' && !!props.server?.id?.trim()
  )

  const formErrors = ref(new Map<string, Map<string, string>>())

  watch(
    () => props.emoji,
    () => cleanForm(),
    { immediate: true }
  )

  async function onSubmit() {
    if (!canSubmit.value || !props.server || !props.emoji) return

    error.value = ''
    formErrors.value = new Map()
    submitting.value = true

    try {
      const updatedEmoji = await emojisStore.renameEmoji(props.server.id, props.emoji.id, form.name)
      notify.success(`Updated emoji ${updatedEmoji.name.trim()}`)
      form.name = ''
      emit('success', updatedEmoji)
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
    form.name = props.emoji?.name ?? ''
    submitting.value = false
  }
</script>

<template>
  <form class="custom-form" id="update-emoji-form" novalidate @submit.prevent="onSubmit">
    <p v-if="error" class="custom-form-error" role="alert">{{ error }}</p>
    <p class="custom-form-row" :aria-label="props.server?.name">Server: {{ props.server?.name }}</p>

    <div class="custom-form-row">
      <div class="custom-form-label-wrapper">
        <label for="file-input">Emoji</label>
      </div>
      <img class="mx-auto h-40 w-40 border-1 object-cover" :src="props.emoji?.url" alt="emoji" />
    </div>

    <div class="custom-form-row">
      <div class="custom-form-label-wrapper">
        <label for="update-emoji-name">Emoji Name *</label>
      </div>
      <div class="custom-form-input-wrapper">
        <input
          id="update-emoji-name"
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

    <button class="button-action" type="submit" :disabled="!canSubmit">Update Emoji</button>
  </form>
</template>
