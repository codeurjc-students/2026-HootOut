import PermissionsService from '@/services/permissions/PermissionsService'
import type { ServerPermissionType } from '@/types'
import { defineStore } from 'pinia'
import { ref } from 'vue'

export const userPermissionsStore = defineStore('userPermissionsStore', () => {
  const userPermissions = ref<ServerPermissionType[]>([])
  const currentServerId = ref<string>('')

  function setServerPermissions(serverId: string, permissions: ServerPermissionType[]) {
    currentServerId.value = serverId
    userPermissions.value = [...permissions]
  }

  async function getServerPermissions(serverId: string) {
    if (currentServerId.value !== serverId) {
      userPermissions.value = await PermissionsService.getUserPermissions(serverId)
    }
    return userPermissions.value
  }

  return { setServerPermissions, getServerPermissions, userPermissions }
})
