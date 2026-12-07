<script setup lang="ts">
  import GoBackLink from '@/components/shared/GoBackLink.vue'
  import { serverInfoStore } from '@/stores/serverInfo'
  import { ServerPermissionType } from '@/types'
  import { storeToRefs } from 'pinia'
  import { computed } from 'vue'
  import { RouterLink, useRoute } from 'vue-router'
  import { usePermissions } from '@/composables/usePermissions'

  const { hasPermissions } = usePermissions()
  const route = useRoute()

  const { currentServer } = storeToRefs(serverInfoStore())

  // On mobile only one side is shown: the list on the members page itself,
  // and the selected view (active members, invitations...) on its child routes
  const mobileClass = computed(() =>
    route.name == 'serverMembers' ? 'settings-side-bar' : 'settings-view'
  )
</script>

<template>
  <div class="settings-container grid h-full overflow-hidden border-1 md:grid-cols-[200px_1fr]">
    <div class="border-left-1 settings-side-bar flex w-full grow flex-col" :class="mobileClass">
      <GoBackLink class="p-2 text-sm font-semibold" :to="{ name: 'serverSettings' }">
        Server Members:
      </GoBackLink>
      <h2 class="px-4 pt-0 pb-2 text-sm font-semibold border-bottom-1 md:hidden">
        Server: {{ currentServer?.name }}
      </h2>

      <h2 class="mt-[1px] hidden p-4 text-xl font-semibold border-bottom-1 md:block">
        Server Members:
      </h2>
      <RouterLink
        :to="{ name: 'serverActiveMembers' }"
        class="pointer px-4 py-2 border-bottom-1 hover:background-light"
        active-class="background-light"
        >Active Members</RouterLink
      >
      <RouterLink
        v-if="hasPermissions(ServerPermissionType.AddMembers)"
        :to="{ name: 'serverInvitations' }"
        class="pointer px-4 py-2 border-bottom-1 hover:background-light"
        active-class="background-light"
        >Server Invitations
      </RouterLink>
    </div>
    <div class="settings-view h-full w-full background-soft" :class="mobileClass">
      <router-view />
    </div>
  </div>
</template>
