import { serverInfoStore } from '@/stores/serverInfo'
import type { ServerPermissionType } from '@/types'
import { storeToRefs } from 'pinia'

export function usePermissions() {
  const { serverPermissions } = storeToRefs(serverInfoStore())
  const hasPermissions = (...perms: ServerPermissionType[]) =>
    perms.some((p) => serverPermissions.value.includes(p))
  return { hasPermissions }
}
