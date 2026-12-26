<script setup lang="ts">
  import GoBackLink from '@/components/shared/GoBackLink.vue'
  import { usePermissions } from '@/composables/usePermissions'
  import notify from '@/services/notifications/NotificationService'
  import PermissionsService from '@/services/permissions/PermissionsService'
  import { serverInfoStore } from '@/stores/serverInfo'
  import {
    ServerPermissionType,
    ServerPermissionTypeMapper,
    ServerRoleType,
    type ServerRole,
  } from '@/types'
  import { storeToRefs } from 'pinia'
  import { computed, onMounted, ref } from 'vue'

  const { hasPermissions } = usePermissions()
  const role = defineModel<ServerRole>('role')
  const permissionsToEdit = ref<any[]>()
  const serverInfo = serverInfoStore()
  const { currentServer, serverPermissions } = storeToRefs(serverInfo)

  const canEditRole = computed(() => role?.value?.type !== ServerRoleType.Admin)

  onMounted(async () => {
    await getServerPermissions()
  })

  async function getServerPermissions() {
    if (!currentServer.value || !role.value) return

    try {
      await serverInfo.getCurrentServerPermissions()

      const rolePermissions = await PermissionsService.getRolePermissions(
        currentServer.value.id,
        role.value.id
      )

      const allPermissions = Object.values(ServerPermissionType).filter(
        (v) => typeof v === 'number'
      )

      permissionsToEdit.value = []

      allPermissions.forEach((permission) => {
        if (permission == ServerPermissionType.Undefined) return
        permissionsToEdit.value!.push({
          value: permission,
          enabled: rolePermissions.includes(permission),
          disabled: !serverPermissions.value.includes(permission),
        })
      })
    } catch (err) {
      notify.error(`Error getting the permissions from the server`)
    }
  }

  async function updatePermissions() {
    if (!currentServer.value || !role.value) return

    const canEditPermissions = permissionsToEdit.value?.filter((permission) =>
      serverPermissions.value.includes(permission.value)
    )

    const addPermissions =
      canEditPermissions?.filter((x) => x.enabled).map((x) => x.value as ServerPermissionType) ?? []
    const removePermissions =
      canEditPermissions?.filter((x) => !x.enabled).map((x) => x.value as ServerPermissionType) ??
      []

    try {
      await PermissionsService.updateRolePermissions(
        { addPermissions, removePermissions },
        currentServer.value?.id,
        role.value?.id
      )
      notify.success(`Updated permissions saved`)
    } catch (err) {
      notify.error(`Error updating permissions`)
    }

    await getServerPermissions()
  }
</script>

<template>
  <div
    class="flex h-full w-full flex-col background-primary p-0 md:border-1 md:background-soft md:p-4"
  >
    <GoBackLink class="p-2 text-sm font-semibold" :to="{ name: 'roleSettingsSections' }">
      Role Permissions: {{ role?.name }}</GoBackLink
    >
    <h1 class="hidden text-2xl md:block">Role Permissions:</h1>
    <h2 class="px-4 pt-0 pb-2 text-sm font-semibold md:hidden">
      Server: {{ currentServer?.name }}
    </h2>

    <div
      class="mt-0 flex flex-1 flex-col overflow-y-auto rounded-xl border-1 background-primary p-2 text-lg md:mt-4 md:h-[80%] md:p-4"
      v-if="role && hasPermissions(ServerPermissionType.ModifyRoles)"
    >
      <div
        v-for="permission in permissionsToEdit"
        :key="permission.value"
        class="flex justify-between p-4 border-bottom-1 hover:background-light"
      >
        <div>
          {{ ServerPermissionTypeMapper(permission.value) }}
        </div>
        <label class="switch" :for="`permission-${permission.value}`">
          <input
            :id="`permission-${permission.value}`"
            type="checkbox"
            v-model="permission.enabled"
            :disabled="!canEditRole || permission.disabled"
          />
          <span class="slider" :class="canEditRole && !permission.disabled ? 'pointer' : ''"></span>
        </label>
      </div>
    </div>
    <div
      class="m-4 flex justify-end"
      v-if="canEditRole && hasPermissions(ServerPermissionType.ModifyRoles)"
    >
      <button class="button-action w-full md:w-auto" @click="updatePermissions">
        Save Changes
      </button>
    </div>
  </div>
</template>
