<script setup lang="ts">
  import { getValidationErrors } from '@/services/common/utils'
  import notify from '@/services/notifications/NotificationService'
  import PermissionsService from '@/services/permissions/PermissionsService'
  import { ApiError, ValidationError, type ChatServer, type ServerRole } from '@/types'
  import { computed, reactive, ref } from 'vue'

  defineExpose({
    cleanForm,
  })

  const props = defineProps<{
    server?: ChatServer | null
  }>()

  const emit = defineEmits<{
    (e: 'success', role: ServerRole): void
  }>()

  const form = reactive({ name: '' })
  const submitting = ref(false)
  const error = ref('')

  const canSubmit = computed(
    () => !submitting.value && form.name.trim() !== '' && !!props.server?.id?.trim()
  )

  const formErrors = ref(new Map<string, Map<string, string>>())

  async function onSubmit() {
    if (!canSubmit.value || !props.server) return

    error.value = ''
    formErrors.value = new Map()
    submitting.value = true

    try {
      const newRole = await PermissionsService.createServerRole(
        { name: form.name.trim() },
        props.server.id
      )
      notify.success(`Created role ${newRole.name.trim()}`)
      form.name = ''
      emit('success', newRole)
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

  function cleanForm() {
    error.value = ''
    formErrors.value = new Map()
    form.name = ''
    submitting.value = false
  }
</script>

<template>
  <form class="custom-form" id="create-role-form" novalidate @submit.prevent="onSubmit">
    <p class="custom-form-row" :aria-label="props.server?.name">Server: {{ props.server?.name }}</p>
    <p v-if="error" class="custom-form-error" role="alert">{{ error }}</p>

    <div class="custom-form-row">
      <div class="custom-form-label-wrapper">
        <label for="create-role-name">Role Name *</label>
      </div>
      <div class="custom-form-input-wrapper">
        <input
          id="create-role-name"
          class="custom-form-text-input"
          v-model="form.name"
          type="text"
          required
          placeholder="Role name"
          minlength="3"
          maxlength="50"
          autocomplete="off"
        />
      </div>

      <p v-for="err in formErrors.get('Name')?.values()" :key="err" class="custom-form-error">
        {{ err }}
      </p>
    </div>

    <button class="button-action" type="submit" :disabled="!canSubmit">Create Role</button>
  </form>
</template>
