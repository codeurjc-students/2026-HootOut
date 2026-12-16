<script setup lang="ts">
  import GoBackLink from '@/components/shared/GoBackLink.vue'
  import { usePermissions } from '@/composables/usePermissions'
  import PermissionsService from '@/services/permissions/PermissionsService'
  import { serverInfoStore } from '@/stores/serverInfo'
  import { ServerPermissionType, type ServerRole } from '@/types'
  import { storeToRefs } from 'pinia'
  import { computed, ref, watch } from 'vue'
  import { useRoute } from 'vue-router'

  const { currentServer } = storeToRefs(serverInfoStore())
  const { hasPermissions } = usePermissions()
  const role = ref<ServerRole>()

  const route = useRoute()

  const mobileClass = computed(() =>
    route.name == 'roleSettingsSections' ? 'settings-side-bar' : 'settings-view'
  )

  watch(
    () => route.params.roleId,
    async (roleId) => {
      if (roleId && currentServer.value?.id) {
        role.value = await PermissionsService.getServerRole(
          currentServer.value.id,
          roleId as string
        )
      } else {
        role.value = undefined
      }
    },
    {
      immediate: true,
    }
  )
</script>

<template>
  <div class="settings-container grid h-full overflow-hidden border-1 md:grid-cols-[200px_1fr]">
    <div class="border-left-1 settings-side-bar flex w-full grow flex-col" :class="mobileClass">
      <GoBackLink class="p-2 text-sm font-semibold" :to="{ name: 'serverRoles' }">
        Role: {{ role?.name }}
      </GoBackLink>
      <h2 class="px-4 pt-0 pb-2 text-sm font-semibold md:hidden">
        Server: {{ currentServer?.name }}
      </h2>

      <h2 class="mt-[1px] hidden p-4 text-xl font-semibold border-bottom-1 md:block">
        Role: {{ role?.name }}
      </h2>
      <RouterLink
        v-if="hasPermissions(ServerPermissionType.ModifyRoles)"
        :to="{ name: 'roleSettings' }"
        class="pointer px-4 py-2 border-bottom-1 hover:background-light"
        active-class="background-light"
        >Role Settings</RouterLink
      >
      <RouterLink
        v-if="hasPermissions(ServerPermissionType.ModifyRoles)"
        :to="{ name: 'rolePermissions' }"
        class="pointer px-4 py-2 border-bottom-1 hover:background-light"
        active-class="background-light"
        >Permissions</RouterLink
      >
      <RouterLink
        v-if="hasPermissions(ServerPermissionType.ModifyRoles)"
        :to="{ name: 'roleMembers' }"
        class="pointer px-4 py-2 border-bottom-1 hover:background-light"
        active-class="background-light"
        >Role Members</RouterLink
      >
    </div>
    <div class="settings-view h-full w-full background-soft" :class="mobileClass">
      <router-view v-if="role" v-model:role="role" />
    </div>
  </div>
</template>
