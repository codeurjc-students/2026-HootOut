<script setup lang="ts">
  import GoBackLink from '@/components/shared/GoBackLink.vue'
  import PermissionsService from '@/services/permissions/PermissionsService'
  import { serverInfoStore } from '@/stores/serverInfo'
  import { userPermissionsStore } from '@/stores/userPermissions'
  import {
    ServerPermissionType,
    ServerPermissionTypeMapper,
    ServerRoleType,
    type ServerRole,
  } from '@/types'
  import { storeToRefs } from 'pinia'
  import { computed, onMounted, ref } from 'vue'

  const role = defineModel<ServerRole>('role')
  const permissionsToEdit = ref<any[]>()
  const { currentServer } = storeToRefs(serverInfoStore())
  const permissionsStore = userPermissionsStore()
  const { userPermissions } = storeToRefs(permissionsStore)

  const canEditRole = computed(() => role?.value?.type !== ServerRoleType.Admin)

  onMounted(async () => {
    await getServerPermissions()
  })

  async function getServerPermissions() {
    if (!currentServer.value || !role.value) return

    await permissionsStore.getServerPermissions(currentServer.value?.id)

    const rolePermissions = await PermissionsService.getRolePermissions(
      currentServer.value.id,
      role.value.id
    )

    const allPermissions = Object.values(ServerPermissionType).filter((v) => typeof v === 'number')

    permissionsToEdit.value = []

    allPermissions.forEach((permission) => {
      if (permission == ServerPermissionType.Undefined) return
      permissionsToEdit.value!.push({
        value: permission,
        enabled: rolePermissions.includes(permission),
        disabled: !userPermissions.value.includes(permission),
      })
    })
  }

  async function updatePermissions() {
    if (!currentServer.value || !role.value) return

    const canEditPermissions = permissionsToEdit.value?.filter((permission) =>
      userPermissions.value.includes(permission.value)
    )

    const addPermissions =
      canEditPermissions?.filter((x) => x.enabled).map((x) => x.value as ServerPermissionType) ?? []
    const removePermissions =
      canEditPermissions?.filter((x) => !x.enabled).map((x) => x.value as ServerPermissionType) ??
      []

    await PermissionsService.updateRolePermissions(
      { addPermissions, removePermissions },
      currentServer.value?.id,
      role.value?.id
    )

    await getServerPermissions()
  }
</script>

<template>
  <div class="flex h-full flex-col p-4">
    <GoBackLink class="text-sm font-semibold" :to="{ name: 'roleSettingsSections' }">
      Role Settings: {{ role?.name }}</GoBackLink
    >
    <h1 class="mt-2 ml-2 hidden pb-4 text-2xl font-semibold md:block">Role Settings:</h1>
    <div
      class="mt-2 flex flex-1 flex-col overflow-y-auto rounded-xl border-1 background-primary p-2 text-lg md:h-[80%] md:p-4"
      v-if="role"
    >
      <div v-for="permission in permissionsToEdit" class="flex justify-between p-4 border-bottom-1">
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
    <div class="m-4 flex justify-end" v-if="canEditRole">
      <button class="button-action w-full md:w-auto" @click="updatePermissions">
        Save Changes
      </button>
    </div>
  </div>
</template>

<style>
  .switch {
    position: relative;
    display: inline-block;
    font-size: 1rem;
    width: 3.5em;
    height: 2em;
  }

  .switch:disabled {
    background-color: rgb(var(--color-background));
  }

  .switch > input {
    opacity: 0;
    width: 0;
    height: 0;
  }

  .slider {
    position: absolute;
    inset: 0;
    border-radius: 50px;
    border: 2px solid rgb(var(--color-background-light));
  }

  .slider:before {
    position: absolute;
    content: '';
    height: 1.4em;
    width: 1.4em;
    left: 0.2em;
    bottom: 0.2em;
    background-color: rgb(var(--color-text));
    border-radius: inherit;
    transition: all 0.4s cubic-bezier(0.23, 1, 0.32, 1);
  }

  .switch input:checked + .slider {
    background-color: rgb(var(--color-green));
  }

  .switch input:checked + .slider:before {
    transform: translateX(1.5em);
  }
</style>
