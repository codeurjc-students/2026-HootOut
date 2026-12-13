<script setup lang="ts">
  import { usePermissions } from '@/composables/usePermissions.ts'
  import ServerName from '../ServerName.vue'
  import { ServerPermissionType } from '@/types/permissions.ts'
  const { hasPermissions } = usePermissions()
</script>

<template>
  <div>
    <ServerName />
    <div class="flex flex-col">
      <!-- active-class: highlighted on its own route and on its child routes -->
      <RouterLink
        :to="{ name: 'serverProfile' }"
        class="pointer px-4 py-2 border-bottom-1 hover:background-light"
        active-class="background-light"
        >Server Profile</RouterLink
      >
      <RouterLink
        :to="{ name: 'serverRoles' }"
        v-if="hasPermissions(ServerPermissionType.ModifyRoles)"
        class="pointer px-4 py-2 border-bottom-1 hover:background-light"
        active-class="background-light"
        >Roles</RouterLink
      >
      <RouterLink
        :to="{ name: 'serverEmojis' }"
        v-if="hasPermissions(ServerPermissionType.ManageEmojis)"
        class="pointer px-4 py-2 border-bottom-1 hover:background-light"
        active-class="background-light"
        >Emojis</RouterLink
      >
      <RouterLink
        :to="{ name: 'serverStickers' }"
        v-if="hasPermissions(ServerPermissionType.ManageStickers)"
        class="pointer px-4 py-2 border-bottom-1 hover:background-light"
        active-class="background-light"
        >Stickers</RouterLink
      >
      <RouterLink
        :to="{ name: 'serverMembers' }"
        class="pointer px-4 py-2 border-bottom-1 hover:background-light"
        active-class="background-light"
        >Server Members</RouterLink
      >
    </div>
  </div>
</template>
