<script setup lang="ts">
  import GoBackLink from '@/components/shared/GoBackLink.vue'
  import PaginatedTable from '@/components/shared/table/PaginatedTable.vue'
  import ChatServerService from '@/services/chatServer/ChatServerService'
  import { dateTimeMapper } from '@/services/common/utils'
  import { serverInfoStore } from '@/stores/serverInfo'
  import {
    type PageResult,
    type ServerMember,
    type PageRequest,
    ServerPermissionType,
  } from '@/types'
  import { storeToRefs } from 'pinia'
  import UserTag from '@/components/shared/UserTag.vue'
  import { computed, onMounted, ref } from 'vue'
  import wsMessageService from '@/services/common/websocketsMessage/WebSocketsMessageService'
  import SearchInput from '@/components/shared/SearchInput.vue'
  import { usePermissions } from '@/composables/usePermissions'
  import { userInfoStore } from '@/stores/userInfo'
  import notify from '@/services/notifications/NotificationService'

  const { currentServer } = storeToRefs(serverInfoStore())
  const { user } = storeToRefs(userInfoStore())
  const { hasPermissions } = usePermissions()

  const username = ref<string | undefined>()
  const table = ref<InstanceType<typeof PaginatedTable> | null>(null)

  const canKickMembers = computed(() => hasPermissions(ServerPermissionType.KickMembers))

  onMounted(async () => {
    try {
      await wsMessageService.tryReconnect()
    } catch {
      // The members are shown offline; the automatic reconnection keeps trying
    }
  })

  async function getServerMembers(request: PageRequest): Promise<PageResult<ServerMember>> {
    request.search = username.value
    return await ChatServerService.getServerMembers(currentServer.value!.id, request)
  }

  async function searchByUsername(event: InputEvent) {
    if (!(event.currentTarget instanceof HTMLInputElement)) return
    username.value = event?.currentTarget?.value
    await table.value?.getFirstPage()
  }

  async function kickMemberFromServer(member: ServerMember) {
    try {
      await ChatServerService.kickMemberFromServer(currentServer.value!.id, member)
      notify.success(`Kicked member ${member.username.trim()} from the server`)
      await table.value?.refresh()
    } catch {
      notify.error(`Error kicking the member ${member.username.trim()} from the server`)
      // The member stays in the table: the backend rejected the kick (e.g. not enough permissions)
    }
  }
</script>

<template>
  <div class="h-full w-full background-primary p-0 md:border-1 md:background-soft md:p-4">
    <GoBackLink class="p-2 text-sm font-semibold" :to="{ name: 'serverMembers' }">
      Active Members:
    </GoBackLink>
    <h2 class="px-4 pt-0 text-sm font-semibold md:hidden">Server: {{ currentServer?.name }}</h2>
    <h1 class="mb-4 hidden text-2xl md:block">Active Members:</h1>

    <SearchInput
      class="px-4 md:py-2!"
      label="Search Members:"
      :value="username"
      @input="searchByUsername"
      placeholder="User Name"
    />
    <div class="h-[80%] max-h-[80%]">
      <PaginatedTable
        :headers="[
          { key: 'username', name: 'User', canSort: true, default: true },
          { key: 'createdAt', name: 'Joined At', canSort: true, mapper: dateTimeMapper },
        ]"
        :query-function="getServerMembers"
        :has-actions="canKickMembers"
        ref="table"
      >
        <template v-slot:cell-username="{ row }">
          <span class="inline-flex items-center gap-2">
            <UserTag :user="row.data" :user-id="row.data.userId"></UserTag>
          </span>
        </template>

        <template v-slot:actions="{ row }" v-if="canKickMembers">
          <button
            v-if="user.id !== row.data.userId"
            class="pointer button-action py-1!"
            @click="async () => await kickMemberFromServer(row.data)"
          >
            Kick
          </button>
        </template>
      </PaginatedTable>
    </div>
  </div>
</template>
