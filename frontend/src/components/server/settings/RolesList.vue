<script setup lang="ts">
  import GoBackLink from '@/components/shared/GoBackLink.vue'
  import PaginatedTable from '@/components/shared/table/PaginatedTable.vue'
  import { dateTimeMapper } from '@/services/common/utils'
  import { serverInfoStore } from '@/stores/serverInfo'
  import {
    type PageResult,
    type PageRequest,
    type ServerRole,
    ServerPermissionType,
    ServerRoleType,
  } from '@/types'
  import { storeToRefs } from 'pinia'
  import UserTag from '@/components/shared/UserTag.vue'
  import { onMounted, ref, useTemplateRef } from 'vue'
  import wsMessageService from '@/services/common/websocketsMessage/WebSocketsMessageService'
  import PermissionsService from '@/services/permissions/PermissionsService'
  import { useRouter } from 'vue-router'
  import Modal from '@/components/shared/modal/Modal.vue'
  import CreateRoleForm from './roles/CreateRoleForm.vue'
  import { usePermissions } from '@/composables/usePermissions.ts'
  import SearchInput from '@/components/shared/SearchInput.vue'
  import notify from '@/services/notifications/NotificationService.ts'

  const { currentServer } = storeToRefs(serverInfoStore())
  const { hasPermissions } = usePermissions()
  const table = ref<InstanceType<typeof PaginatedTable> | null>(null)
  const createRoleModal = useTemplateRef('create-role-form-modal')
  const router = useRouter()
  const roleName = ref<string | undefined>()

  onMounted(async () => {
    try {
      await wsMessageService.tryReconnect()
    } catch {
      // The members are shown offline; the automatic reconnection keeps trying
    }
  })

  async function getServerRoles(request: PageRequest): Promise<PageResult<ServerRole>> {
    request.search = roleName.value
    return await PermissionsService.getServerRoles(request, currentServer.value!.id)
  }

  async function searchByRoleName(event: InputEvent) {
    if (!(event.currentTarget instanceof HTMLInputElement)) return
    roleName.value = event?.currentTarget?.value
    await table.value?.getFirstPage()
  }

  async function deleteRole(role: ServerRole): Promise<void> {
    try {
      await PermissionsService.deleteServerRole(currentServer.value!.id, role.id)
      notify.success(`Deleted role ${role.name.trim()}`)
      await table.value?.getFirstPage()
    } catch (err) {}
  }

  async function openCreateRoleModal() {
    createRoleModal.value?.open()
  }

  async function onCreateRoleSuccess(role: ServerRole) {
    router.push({ name: 'roleSettings', params: { roleId: role.id } })
  }
</script>

<template>
  <div class="h-full w-full background-primary p-0 md:border-1 md:background-soft md:p-4">
    <GoBackLink class="p-2 text-sm font-semibold" :to="{ name: 'serverSettings' }">
      Roles:
    </GoBackLink>

    <h2 class="px-4 pt-0 text-sm font-semibold md:hidden">Server: {{ currentServer?.name }}</h2>

    <h1 class="mb-4 hidden text-2xl md:block">Roles:</h1>
    <div class="h-[60%] max-h-[70%] md:h-[70%]">
      <SearchInput
        class="p-2"
        label="Search Roles:"
        :value="roleName"
        @input="searchByRoleName"
        placeholder="Role Name"
      />
      <PaginatedTable
        :headers="[
          { key: 'name', name: 'Name', canSort: true, default: true },
          { key: 'createdAt', name: 'Joined At', canSort: true, mapper: dateTimeMapper },
        ]"
        :query-function="getServerRoles"
        :has-actions="true"
        ref="table"
      >
        <template v-slot:cell-username="{ row }">
          <span class="inline-flex items-center gap-2">
            <UserTag :user="row.data" :user-id="row.data.userId"></UserTag>
          </span>
        </template>
        <template v-slot:actions="{ row }">
          <div class="flex justify-center gap-2">
            <RouterLink
              :to="{ name: 'roleSettingsSections', params: { roleId: row.id } }"
              class="button-action py-1!"
            >
              Edit
            </RouterLink>
            <button
              v-if="
                row.data.type == ServerRoleType.Custom &&
                hasPermissions(ServerPermissionType.DeleteRoles)
              "
              class="button-action button-action-danger py-1!"
              @click="async () => await deleteRole(row.data)"
            >
              Delete
            </button>
          </div>
        </template>
      </PaginatedTable>
      <div class="m-4 flex justify-end" v-if="hasPermissions(ServerPermissionType.CreateRoles)">
        <button class="button-action" @click="openCreateRoleModal">Create Role</button>
        <Modal title="Create New Role" ref="create-role-form-modal">
          <template v-slot:body>
            <CreateRoleForm :server="currentServer" @success="onCreateRoleSuccess" />
          </template>
        </Modal>
      </div>
    </div>
  </div>
</template>
