<script setup lang="ts">
  import GoBackLink from '@/components/shared/GoBackLink.vue'
  import { usePermissions } from '@/composables/usePermissions'
  import { dateTimeMapper, getValidationErrors } from '@/services/common/utils'
  import notify from '@/services/notifications/NotificationService'
  import PermissionsService from '@/services/permissions/PermissionsService'
  import { serverInfoStore } from '@/stores/serverInfo'
  import {
    ApiError,
    ServerPermissionType,
    ServerRoleType,
    ServerRoleTypeMapper,
    ValidationError,
    type ServerRole,
  } from '@/types'
  import { storeToRefs } from 'pinia'
  import { computed, reactive, ref } from 'vue'
  import { useRouter } from 'vue-router'

  const { hasPermissions } = usePermissions()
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
      notify.success(`Updated role ${form.name.trim()}`)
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

  async function deleteRole() {
    if (!canDelete.value || !currentServer.value || !role.value) return

    error.value = ''
    formErrors.value = new Map()
    submitting.value = true

    try {
      const id = await PermissionsService.deleteServerRole(currentServer.value?.id, role.value?.id)
      notify.success(`Deleted role ${form.name.trim()}`)
      await router.push({ name: 'serverRoles' })
    } catch (err) {
      error.value = errorMessage(err)
    } finally {
      submitting.value = false
    }
  }
</script>

<template>
  <div
    class="flex h-full w-full flex-col background-primary p-0 md:border-1 md:background-soft md:p-4"
  >
    <GoBackLink class="p-2 text-sm font-semibold" :to="{ name: 'roleSettingsSections' }">
      Role Settings: {{ role?.name }}
    </GoBackLink>
    <h2 class="px-4 pt-0 pb-2 text-sm font-semibold md:hidden">
      Server: {{ currentServer?.name }}
    </h2>
    <h1 class="mb-2 hidden text-2xl md:block">Role Settings:</h1>

    <div class="flex flex-col px-4 text-lg md:p-0 xl:max-w-[720px]" v-if="role">
      <p v-if="error" class="custom-form-error" role="alert">{{ error }}</p>
      <form class="custom-form" id="update-role-form" novalidate @submit.prevent="onSubmit">
        <div class="custom-form-row mt-0! border-bottom-1">
          <div class="custom-form-label-wrapper">
            <label for="update-role-name">Role Name: * </label>
          </div>
          <div
            class="custom-form-input-wrapper mb-2"
            v-if="canEditRole && hasPermissions(ServerPermissionType.ModifyRoles)"
          >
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
          <div class="mb-2" v-else>
            {{ role.name }}
          </div>

          <p v-for="err in formErrors.get('Name')?.values()" :key="err" class="custom-form-error">
            {{ err }}
          </p>
        </div>
        <div class="pointer relative py-2 border-bottom-1" v-if="role.type">
          <div class="font-semibold">Role Type:</div>
          <div class="w-fit" v-tooltip:bottom="'Only Custom roles can be modified'">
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

        <div class="flex flex-col md:flex-row md:gap-4">
          <button
            v-if="canEditRole && hasPermissions(ServerPermissionType.ModifyRoles)"
            class="button-action mt-4"
            type="submit"
            :disabled="!canSubmit"
          >
            Update Role
          </button>

          <button
            v-if="canEditRole && hasPermissions(ServerPermissionType.DeleteRoles)"
            class="button-action button-action-danger mt-4"
            type="button"
            :disabled="!canDelete"
            @click="deleteRole"
          >
            Delete Role
          </button>
        </div>
      </form>
    </div>
  </div>
</template>
