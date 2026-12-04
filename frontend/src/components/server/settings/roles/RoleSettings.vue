<script setup lang="ts">
  import { dateTimeMapper, getValidationErrors } from '@/services/common/utils'
  import PermissionsService from '@/services/permissions/PermissionsService'
  import { serverInfoStore } from '@/stores/serverInfo'
  import {
    ApiError,
    ServerRoleType,
    ServerRoleTypeMapper,
    ValidationError,
    type ServerRole,
  } from '@/types'
  import { storeToRefs } from 'pinia'
  import { computed, reactive, ref } from 'vue'
  import { useRouter } from 'vue-router'

  const { currentServer } = storeToRefs(serverInfoStore())

  const role = defineModel<ServerRole>('role')

  const router = useRouter()

  const form = reactive({ name: role?.value?.name ?? '' })
  const submitting = ref(false)
  const error = ref('')
  const formErrors = ref(new Map<string, Map<string, string>>())

  const canEditRole = computed(() => role?.value?.type == ServerRoleType.Custom)
  const canSubmit = computed(
    () => !submitting.value && form.name.trim() !== '' && canEditRole.value
  )
  const canDelete = computed(() => !submitting.value && canEditRole.value)

  function errorMessage(err: unknown): string {
    return err instanceof ApiError && err.status < 500
      ? err.message
      : 'Something went wrong. Please try again.'
  }

  async function onSubmit() {
    if (!canSubmit.value || !role?.value) return

    error.value = ''
    formErrors.value = new Map()
    submitting.value = true

    try {
      const updatedRole = await PermissionsService.updateServerRole(
        {
          name: form.name.trim(),
        },
        currentServer.value!.id,
        role.value.id
      )
      form.name = updatedRole.name
      role.value = updatedRole
    } catch (err) {
      error.value = errorMessage(err)

      if (err instanceof ValidationError && err.status == 400) {
        error.value = 'Please review the form.'
        formErrors.value = getValidationErrors(err)
      }
    } finally {
      submitting.value = false
    }
  }

  // Restores the name of the channel and removes the errors
  function cleanForm() {
    error.value = ''
    formErrors.value = new Map()
    form.name = role.value?.name ?? ''
    submitting.value = false
  }

  async function deleteRole() {
    if (!canDelete.value || !currentServer.value || !role.value) return

    error.value = ''
    formErrors.value = new Map()
    submitting.value = true

    try {
      const id = await PermissionsService.deleteServerRole(currentServer.value?.id, role.value?.id)
      router.push({ name: 'serverRoles' })
    } catch (err) {
      error.value = errorMessage(err)
    } finally {
      submitting.value = false
    }
  }
</script>

<template>
  <div class="p-4">
    <GoBackLink :to="{ name: 'roleSettings' }"> Role Settings: </GoBackLink>
    <h1 class="mt-2 ml-2 hidden text-2xl font-semibold md:block">Role Settings:</h1>
    <div class="flex flex-col p-2 text-lg md:p-4" v-if="role">
      <form class="custom-form" id="update-role-form" novalidate @submit.prevent="onSubmit">
        <div class="custom-form-row">
          <div class="custom-form-label-wrapper">
            <label for="update-role-name">Role Name *</label>
          </div>
          <div class="custom-form-input-wrapper" v-if="canEditRole">
            <input
              id="update-role-name"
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
          <div class="font-semibold" v-if="!canEditRole">{{ role.name }}</div>

          <p
            v-for="err in formErrors.get('Name')?.values()"
            :key="err"
            class="custom-form-field-error"
          >
            {{ err }}
          </p>
        </div>
        <div class="pointer relative py-2" v-if="role.type">
          <div class="font-semibold">Role Type:</div>
          <div v-tooltip:bottom="'Only Custom roles can be modified'">
            {{ ServerRoleTypeMapper(role.type) }}
          </div>
        </div>
        <div class="py-2 border-bottom-1" v-if="role.createdAt">
          <div class="font-semibold">Role Created:</div>
          <div>{{ dateTimeMapper(role.createdAt) }}</div>
        </div>
        <div class="py-2 border-bottom-1" v-if="role.modifiedAt">
          <div class="font-semibold">Role Updated:</div>
          <div>{{ dateTimeMapper(role.modifiedAt) }}</div>
        </div>

        <button v-if="canEditRole" class="button-action" type="submit" :disabled="!canSubmit">
          Update Role
        </button>

        <button
          v-if="canEditRole"
          class="button-action button-action-danger"
          type="button"
          :disabled="!canDelete"
          @click="deleteRole"
        >
          Delete Role
        </button>
      </form>
    </div>
  </div>
</template>
