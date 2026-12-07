import { describe, it, expect, beforeEach } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { usePermissions } from '@/composables/usePermissions'
import { serverInfoStore } from '@/stores/serverInfo'
import { ServerPermissionType } from '@/types'
import {
  ALL_PERMISSIONS,
  grantAllPermissions,
  permissionName,
  setPermissions,
} from '@/test-utils/permissions'

describe('usePermissions', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
  })

  it('has no permissions before the permissions of a server are loaded', () => {
    const { hasPermissions } = usePermissions()

    ALL_PERMISSIONS.forEach((permission) => expect(hasPermissions(permission)).toBe(false))
  })

  it.each(ALL_PERMISSIONS.map((p) => [permissionName(p), p]))(
    'with only %s, has that permission and none of the others',
    (_, permission) => {
      setPermissions(permission as ServerPermissionType)
      const { hasPermissions } = usePermissions()

      expect(hasPermissions(permission as ServerPermissionType)).toBe(true)
      ALL_PERMISSIONS.filter((p) => p != permission).forEach((other) =>
        expect(hasPermissions(other), permissionName(other)).toBe(false)
      )
    }
  )

  it('an admin (all the permissions) has every permission', () => {
    grantAllPermissions()
    const { hasPermissions } = usePermissions()

    ALL_PERMISSIONS.forEach((permission) => expect(hasPermissions(permission)).toBe(true))
  })

  it('with several permissions, is true when the user has any of them', () => {
    setPermissions(ServerPermissionType.DeleteChannels)
    const { hasPermissions } = usePermissions()

    expect(
      hasPermissions(ServerPermissionType.UpdateChannels, ServerPermissionType.DeleteChannels)
    ).toBe(true)
    expect(
      hasPermissions(ServerPermissionType.UpdateChannels, ServerPermissionType.CreateChannels)
    ).toBe(false)
  })

  it('is false when it is called without permissions', () => {
    grantAllPermissions()
    const { hasPermissions } = usePermissions()

    expect(hasPermissions()).toBe(false)
  })

  it('Undefined is never a permission of the user', () => {
    grantAllPermissions()
    const { hasPermissions } = usePermissions()

    expect(hasPermissions(ServerPermissionType.Undefined)).toBe(false)
  })

  it('follows the permissions of the store when they change', () => {
    const { hasPermissions } = usePermissions()

    setPermissions(ServerPermissionType.SendMessages)
    expect(hasPermissions(ServerPermissionType.SendMessages)).toBe(true)

    setPermissions()
    expect(hasPermissions(ServerPermissionType.SendMessages)).toBe(false)
  })

  it('uses only the permissions of the current server', async () => {
    const store = serverInfoStore()
    await store.setCurrentServerSettings({ id: 'A' } as never)
    setPermissions(...ALL_PERMISSIONS)
    const { hasPermissions } = usePermissions()

    // Admin in A. When the user opens B, nothing of A is kept
    await store.setCurrentServerSettings({ id: 'B' } as never)

    expect(hasPermissions(...ALL_PERMISSIONS)).toBe(false)
  })
})
