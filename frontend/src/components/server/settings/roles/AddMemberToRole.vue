<script setup lang="ts">
  import { storeToRefs } from 'pinia'
  import { serverInfoStore } from '@/stores/serverInfo.ts'
  import PaginatedTable from '@/components/shared/table/PaginatedTable.vue'
  import PermissionsService from '@/services/permissions/PermissionsService.ts'
  import type {
    PageRequest,
    PageResult,
    ServerMember,
    MemberRole,
    ServerRole,
  } from '@/types/index.ts'
  import UserTag from '@/components/shared/UserTag.vue'
  import { ref } from 'vue'
  import SearchInput from '@/components/shared/SearchInput.vue'
  import notify from '@/services/notifications/NotificationService'

  const { currentServer } = storeToRefs(serverInfoStore())
  const role = defineModel<ServerRole>('role')
  const table = ref<InstanceType<typeof PaginatedTable> | null>(null)
  const username = ref<string | undefined>()

  const emit = defineEmits<{
    (e: 'success', memberRole: MemberRole): void
  }>()

  async function getMembersNotInRole(request: PageRequest): Promise<PageResult<MemberRole>> {
    request.search = username.value
    return await PermissionsService.getMembersNotInRole(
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

  async function addMemberToRole(member: ServerMember) {
    const memberRole = await PermissionsService.addMemberToRole(
      { serverMemberId: member.id },
      currentServer.value!.id,
      role.value!.id
    )
    notify.success(`Member ${member.username.trim()} added to role ${role.value?.name}`)
    emit('success', memberRole)
  }
</script>

<template>
  <div class="flex h-[80vh] flex-col pt-4 md:h-[60vh]">
    <SearchInput
      class="mb-2"
      label="Search Members:"
      :value="username"
      @input="searchByUsername"
      placeholder="User Name"
    />
    <PaginatedTable
      :headers="[{ key: 'username', name: 'User', canSort: true, default: true }]"
      :query-function="getMembersNotInRole"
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
          <button class="button-action py-1!" @click="async () => await addMemberToRole(row.data)">
            Add
          </button>
        </div>
      </template>
    </PaginatedTable>
  </div>
</template>
