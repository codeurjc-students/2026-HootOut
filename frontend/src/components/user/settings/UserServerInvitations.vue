<script setup lang="ts">
  import GoBackLink from '@/components/shared/GoBackLink.vue'
  import SearchInput from '@/components/shared/SearchInput.vue'
  import PaginatedTable from '@/components/shared/table/PaginatedTable.vue'
  import ChatServerService from '@/services/chatServer/ChatServerService'
  import { dateTimeMapper } from '@/services/common/utils'
  import notify from '@/services/notifications/NotificationService'
  import {
    InvitationStatus,
    type PageRequest,
    type PageResult,
    type ServerInvitation,
  } from '@/types'
  import { ref } from 'vue'
  import { useRouter } from 'vue-router'

  const table = ref<InstanceType<typeof PaginatedTable> | null>(null)
  const router = useRouter()
  const serverName = ref<string | undefined>()

  async function getUserInvitations(request: PageRequest): Promise<PageResult<ServerInvitation>> {
    request.search = serverName.value
    return await ChatServerService.getUserServerInvitations(request)
  }

  async function searchByServerName(event: InputEvent) {
    if (!(event.currentTarget instanceof HTMLInputElement)) return
    serverName.value = event?.currentTarget?.value
    await table.value?.getFirstPage()
  }

  // Ids of the invitations being updated, to disable their buttons and ignore double clicks
  const updating = ref(new Set<string>())

  async function updateInvitation(
    invitation: { id: string; serverName: any },
    status: InvitationStatus
  ) {
    if (updating.value.has(invitation.id)) return

    updating.value.add(invitation.id)
    try {
      await ChatServerService.updateServerInvitation({ id: invitation.id, status })

      if (status == InvitationStatus.Accepted) {
        notify.success(`Accepted server ${invitation.serverName?.value?.trim()} invitation`)
        // Reloads the app so the new server appears in the server list
        router.go(0)
      } else {
        // Reloads the current page with the table's own loading state and error handling
        notify.success(`Rejected server ${invitation.serverName?.value?.trim()} invitation`)
        await table.value?.refresh()
      }
    } catch (err) {
      notify.error(`Error updating server ${invitation.serverName?.value?.trim()} invitation`)
    } finally {
      updating.value.delete(invitation.id)
    }
  }

  // ReceivedFriendRequests.vue
  const acceptInvitation = (row: { id: string; serverName: any }) =>
    updateInvitation(row, InvitationStatus.Accepted)
  const rejectInvitation = (row: { id: string; serverName: any }) =>
    updateInvitation(row, InvitationStatus.Rejected)
</script>

<template>
  <div class="h-full w-full background-primary p-0 md:border-1 md:background-soft md:p-4">
    <GoBackLink class="p-2 text-sm font-semibold" :to="{ name: 'userSettings' }">
      Server Invitations:
    </GoBackLink>
    <h1 class="mb-4 hidden text-2xl md:block">Server Invitations:</h1>

    <SearchInput
      class="px-2 py-2"
      label="Search Invitations:"
      :value="serverName"
      @input="searchByServerName"
      placeholder="Server Name"
    />
    <div class="h-[80%] max-h-[80%]">
      <PaginatedTable
        :headers="[
          { key: 'serverName', name: 'Server', canSort: true, default: true },
          { key: 'username', name: 'Invited By', canSort: true },
          { key: 'createdAt', name: 'Invited Date', canSort: true, mapper: dateTimeMapper },
        ]"
        :query-function="getUserInvitations"
        :has-actions="true"
        ref="table"
      >
        <template v-slot:actions="{ row }">
          <div class="flex justify-center gap-2">
            <button
              class="pointer button-action py-1!"
              :disabled="updating.has(row.id)"
              @click="async () => await acceptInvitation(row)"
            >
              Join
            </button>
            <button
              class="pointer button-action py-1!"
              :disabled="updating.has(row.id)"
              @click="async () => await rejectInvitation(row)"
            >
              Reject
            </button>
          </div>
        </template>
      </PaginatedTable>
    </div>
  </div>
</template>
