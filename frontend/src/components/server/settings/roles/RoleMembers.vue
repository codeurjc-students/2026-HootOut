<script setup lang="ts">
  import { storeToRefs } from 'pinia'
  import { serverInfoStore } from '@/stores/serverInfo.ts'
  import { onMounted, ref, useTemplateRef } from 'vue'
  import { dateTimeMapper } from '@/services/common/utils.ts'
  import GoBackLink from '@/components/shared/GoBackLink.vue'
  import PaginatedTable from '@/components/shared/table/PaginatedTable.vue'
  import PermissionsService from '@/services/permissions/PermissionsService.ts'
  import { ServerPermissionType, type MemberRole, type ServerRole } from '@/types/permissions.ts'
  import type { PageRequest, PageResult } from '@/types/index.ts'
  import UserTag from '@/components/shared/UserTag.vue'
  import Modal from '@/components/shared/modal/Modal.vue'
  import AddMemberToRole from './AddMemberToRole.vue'
  import wsMessageService from '@/services/common/websocketsMessage/WebSocketsMessageService.ts'
  import { usePermissions } from '@/composables/usePermissions.ts'
  import SearchInput from '@/components/shared/SearchInput.vue'
  import notify from '@/services/notifications/NotificationService.ts'

  const { currentServer } = storeToRefs(serverInfoStore())
  const { hasPermissions } = usePermissions()
  const role = defineModel<ServerRole>('role')
  const table = ref<InstanceType<typeof PaginatedTable> | null>(null)
  const username = ref<string | undefined>()

  const addMemberToRolModal = useTemplateRef('add-member-role-modal')

  onMounted(async () => {
    try {
      await wsMessageService.tryReconnect()
    } catch {
      // The members are shown offline; the automatic reconnection keeps trying
    }
  })

  async function getMembersInRole(request: PageRequest): Promise<PageResult<MemberRole>> {
    request.search = username.value
    return await PermissionsService.getMembersInRole(
      currentServer.value!.id,
      role.value!.id,
      request
    )
  }

  async function searchByUsername(event: InputEvent) {
    if (!(event.currentTarget instanceof HTMLInputElement)) return
    username.value = event?.currentTarget?.value
    await table.value?.getFirstPage()
  }

  async function removeMemberFromRole(memberRole: MemberRole): Promise<void> {
    try {
      await PermissionsService.removeMemberFromRole(
        currentServer.value!.id,
        role.value!.id,
        memberRole.serverMemberId
      )
      notify.success(`Member ${memberRole.username?.trim()} removed from role ${role.value?.name}`)
      await table.value?.refresh()
    } catch (err) {}
  }

  async function openAddMemberToRoleModal() {
    addMemberToRolModal.value?.open()
  }

  async function onAddedMemberSuccess(memberRole: MemberRole) {
    addMemberToRolModal.value?.close()
    await table.value?.getFirstPage()
  }
</script>

<template>
  <div
    class="flex h-full w-full flex-col background-primary p-0 md:border-1 md:background-soft md:p-4"
  >
    <GoBackLink class="p-2 text-sm font-semibold" :to="{ name: 'roleSettingsSections' }">
      Role Members: {{ role?.name }}
    </GoBackLink>
    <h2 class="px-4 pt-0 text-sm font-semibold md:hidden">Server: {{ currentServer?.name }}</h2>

    <h1 class="hidden text-2xl md:block">Role Members:</h1>
    <div class="flex grow-1 flex-col px-4">
      <SearchInput
        class="py-2!"
        label="Search Members:"
        :value="username"
        @input="searchByUsername"
        placeholder="User Name"
      />
      <PaginatedTable
        :headers="[
          { key: 'username', name: 'Username', canSort: true, default: true },
          { key: 'createdAt', name: 'Added To Role', canSort: true, mapper: dateTimeMapper },
        ]"
        :query-function="getMembersInRole"
        :has-actions="true"
        ref="table"
      >
        <template v-slot:cell-username="{ row }">
          <span class="inline-flex items-center gap-2">
            <UserTag :user="row.data" :user-id="row.data.userId"></UserTag>
          </span>
        </template>
        <template v-slot:actions="{ row }">
          <div
            class="flex justify-center gap-2"
            v-if="hasPermissions(ServerPermissionType.AssignRoles)"
          >
            <button
              class="button-action py-1!"
              @click="async () => await removeMemberFromRole(row.data)"
            >
              Remove
            </button>
          </div>
        </template>
      </PaginatedTable>
      <div class="m-4 flex justify-end" v-if="hasPermissions(ServerPermissionType.AssignRoles)">
        <button class="button-action" @click="openAddMemberToRoleModal">Add Member</button>
        <Modal title="Add Member to Role" ref="add-member-role-modal">
          <template v-slot:body>
            <AddMemberToRole :server="currentServer" :role="role" @success="onAddedMemberSuccess" />
          </template>
        </Modal>
      </div>
    </div>
  </div>
</template>
