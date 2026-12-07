import { serverInfoStore } from '@/stores/serverInfo'
import { ServerPermissionType } from '@/types'

// Every real permission (without Undefined): the ones an admin gets
export const ALL_PERMISSIONS: ServerPermissionType[] = Object.values(ServerPermissionType).filter(
  (v): v is ServerPermissionType => typeof v === 'number' && v !== ServerPermissionType.Undefined
)

// Display name of a permission, for test titles
export const permissionName = (permission: ServerPermissionType) =>
  ServerPermissionType[permission] as string

// The permissions the current user has in the current server. Needs an active Pinia
export function setPermissions(...permissions: ServerPermissionType[]) {
  serverInfoStore().serverPermissions = [...permissions]
}

export const grantAllPermissions = () => setPermissions(...ALL_PERMISSIONS)
export const removeAllPermissions = () => setPermissions()
