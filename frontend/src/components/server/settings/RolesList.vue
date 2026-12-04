<script setup lang="ts">
  import GoBackLink from '@/components/shared/GoBackLink.vue'
  import PaginatedTable from '@/components/shared/table/PaginatedTable.vue'
  import { dateTimeMapper } from '@/services/common/utils'
  import { serverInfoStore } from '@/stores/serverInfo'
  import type { PageResult, PageRequest, ServerRole } from '@/types'
  import { storeToRefs } from 'pinia'
  import UserTag from '@/components/shared/UserTag.vue'
  import { onMounted, ref } from 'vue'
  import wsMessageService from '@/services/common/websocketsMessage/WebSocketsMessageService'
  import PermissionsService from '@/services/permissions/PermissionsService'

  const { currentServer } = storeToRefs(serverInfoStore())
  const table = ref<InstanceType<typeof PaginatedTable> | null>(null)

  onMounted(async () => {
    try {
      await wsMessageService.tryReconnect()
    } catch {
      // The members are shown offline; the automatic reconnection keeps trying
    }
  })

  async function getServerRoles(request: PageRequest): Promise<PageResult<ServerRole>> {
    return await PermissionsService.getServerRoles(request, currentServer.value!.id)
  }

  async function deleteRole(role: ServerRole): Promise<void> {
    try {
      await PermissionsService.deleteServerRole(currentServer.value!.id, role.id)
      await table.value?.refresh()
    } catch (err) {}
  }
</script>

<template>
  <div class="h-full w-full background-primary p-0 md:border-1 md:background-soft md:p-4">
    <GoBackLink class="p-2 text-sm font-semibold" :to="{ name: 'serverSettings' }">
      Roles:
    </GoBackLink>
    <h2 class="px-4 pt-0 pb-2 text-sm font-semibold md:hidden">Roles:</h2>

    <h1 class="py- mb-4 hidden text-2xl md:block">Roles:</h1>
    <div class="h-[80%] max-h-[80%]">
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
              class="pointer button-action py-1!"
            >
              Edit
            </RouterLink>
            <button class="pointer button-action py-1!" @click="async () => await deleteRole(row)">
              Delete
            </button>
          </div>
        </template>
      </PaginatedTable>
    </div>
  </div>
</template>
