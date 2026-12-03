<script setup lang="ts">
  import GoBackLink from '@/components/shared/GoBackLink.vue'
  import PaginatedTable from '@/components/shared/table/PaginatedTable.vue'
  import ChatServerService from '@/services/chatServer/ChatServerService'
  import { dateTimeMapper } from '@/services/common/utils'
  import { serverInfoStore } from '@/stores/serverInfo'
  import type { PageResult, ServerMember, PageRequest } from '@/types'
  import { storeToRefs } from 'pinia'
  import UserTag from '@/components/shared/UserTag.vue'
  import { onMounted } from 'vue'
  import wsMessageService from '@/services/common/websocketsMessage/WebSocketsMessageService'

  const { currentServer } = storeToRefs(serverInfoStore())

  onMounted(async () => {
    try {
      await wsMessageService.tryReconnect()
    } catch {
      // The members are shown offline; the automatic reconnection keeps trying
    }
  })

  async function getServerMembers(request: PageRequest): Promise<PageResult<ServerMember>> {
    return await ChatServerService.getServerMembers(currentServer.value!.id, request)
  }
</script>

<template>
  <div class="h-full w-full background-primary p-0 md:border-1 md:background-soft md:p-4">
    <GoBackLink class="p-2 text-sm font-semibold" :to="{ name: 'serverMembers' }">
      Roles:
    </GoBackLink>
    <h2 class="px-4 pt-0 pb-2 text-sm font-semibold md:hidden">Roles:</h2>

    settings sections
  </div>
</template>
