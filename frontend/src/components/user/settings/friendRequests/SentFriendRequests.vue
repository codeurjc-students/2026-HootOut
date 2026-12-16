<script setup lang="ts">
  import GoBackLink from '@/components/shared/GoBackLink.vue'
  import SearchInput from '@/components/shared/SearchInput.vue'
  import PaginatedTable from '@/components/shared/table/PaginatedTable.vue'
  import { dateTimeMapper } from '@/services/common/utils'
  import FriendsService from '@/services/friendsService/FriendsService'
  import notify from '@/services/notifications/NotificationService'
  import {
    InvitationStatus,
    InvitationStatusMapper,
    type FriendRequest,
    type PageRequest,
    type PageResult,
  } from '@/types'
  import { ref } from 'vue'

  const table = ref<InstanceType<typeof PaginatedTable> | null>(null)
  const username = ref<string | undefined>()

  async function searchByUsername(event: InputEvent) {
    if (!(event.currentTarget instanceof HTMLInputElement)) return
    username.value = event?.currentTarget?.value
    await table.value?.getFirstPage()
  }

  async function getSentFriendRequests(request: PageRequest): Promise<PageResult<FriendRequest>> {
    request.search = username.value
    return await FriendsService.getSentFriendRequests(request)
  }

  // Ids of the friend requests being revoked, to disable their button and ignore double clicks
  const revoking = ref(new Set<string>())

  async function revokeFriendRequest(friendRequest: { id: string; username: any }) {
    if (revoking.value.has(friendRequest.id)) return

    revoking.value.add(friendRequest.id)
    try {
      await FriendsService.updateFriendRequest({
        id: friendRequest.id,
        status: InvitationStatus.Revoked,
      })
      // Reloads the current page with the table's own loading state and error handling
      notify.success(`Revoked ${friendRequest.username?.value} friend invitation`)
      await table.value?.refresh()
    } catch (err) {
      // TODO: show the error to the user. The friend request stays as it was.
      notify.error(`Error revoking ${friendRequest.username?.value} friend invitation`)
    } finally {
      revoking.value.delete(friendRequest.id)
    }
  }
</script>

<template>
  <div class="h-full w-full background-soft p-0 md:border-1 md:p-4">
    <GoBackLink class="p-2 text-sm font-semibold" :to="{ name: 'friendRequests' }">
      Sent Friend Requests:
    </GoBackLink>

    <h1 class="mb-4 hidden text-2xl md:block">Sent Friend Requests:</h1>
    <SearchInput
      class="px-2 py-2"
      label="Search Invitations:"
      :value="username"
      @input="searchByUsername"
      placeholder="User Name"
    />
    <div class="h-[80%] max-h-[80%]">
      <PaginatedTable
        :headers="[
          { key: 'username', name: 'Username', canSort: true, default: true },
          { key: 'status', name: 'Status', canSort: true, mapper: InvitationStatusMapper },
          { key: 'createdAt', name: 'Invited Date', canSort: true, mapper: dateTimeMapper },
          { key: 'modifiedAt', name: 'Last Update', canSort: true, mapper: dateTimeMapper },
        ]"
        :query-function="getSentFriendRequests"
        :has-actions="true"
        ref="table"
      >
        <template v-slot:actions="{ row }">
          <button
            class="pointer button-action py-1!"
            :disabled="revoking.has(row.id)"
            @click="async () => await revokeFriendRequest(row)"
          >
            Revoke
          </button>
        </template>
      </PaginatedTable>
    </div>
  </div>
</template>
