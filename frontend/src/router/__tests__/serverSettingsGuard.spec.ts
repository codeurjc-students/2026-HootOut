import { describe, it, expect, vi, beforeEach } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { ApiError, ServerPermissionType, type ChatServer } from '@/types'

// ---------- mocks ----------

const mocks = vi.hoisted(() => ({
  serverService: { getServerById: vi.fn() },
  permissionsService: { getUserPermissions: vi.fn() },
  auth: { ready: true, isAuthenticated: true, init: vi.fn() },
}))
vi.mock('@/services/chatServer/ChatServerService', () => ({ default: mocks.serverService }))
vi.mock('@/services/permissions/PermissionsService', () => ({
  default: mocks.permissionsService,
}))
vi.mock('@/stores/auth', () => ({ useAuthStore: () => mocks.auth }))

const { serverService, permissionsService } = mocks

// The real router of the app, with its guards
const { default: router } = await import('@/router')
const { serverInfoStore } = await import('@/stores/serverInfo')

const server = (id: string) => ({ id, name: `Server ${id}`, channels: [] }) as unknown as ChatServer

describe('server settings route guard', () => {
  beforeEach(async () => {
    setActivePinia(createPinia())
    vi.resetAllMocks()
    serverService.getServerById.mockImplementation(async (id: string) => server(id))
    permissionsService.getUserPermissions.mockResolvedValue([ServerPermissionType.SendMessages])
    // Each test starts outside the server settings, so the guard runs when entering them
    await router.push('/chat')
  })

  it('loads the server and the permissions of the user in it before entering', async () => {
    permissionsService.getUserPermissions.mockResolvedValueOnce([ServerPermissionType.ModifyRoles])

    await router.push('/settings/server/A/profile')

    expect(router.currentRoute.value.name).toBe('serverProfile')
    expect(serverService.getServerById).toHaveBeenCalledWith('A')
    expect(permissionsService.getUserPermissions).toHaveBeenCalledExactlyOnceWith('A')
    expect(serverInfoStore().currentServer?.id).toBe('A')
    expect(serverInfoStore().serverPermissions).toEqual([ServerPermissionType.ModifyRoles])
  })

  it('lets a member without permissions into the settings (they can see the profile)', async () => {
    permissionsService.getUserPermissions.mockResolvedValueOnce([])

    await router.push('/settings/server/A/profile')

    expect(router.currentRoute.value.name).toBe('serverProfile')
    expect(serverInfoStore().serverPermissions).toEqual([])
  })

  it('goes to the chat when the server does not exist', async () => {
    serverService.getServerById.mockResolvedValueOnce(undefined)

    await router.push('/settings/server/A/profile')

    expect(router.currentRoute.value.name).toBe('chat')
    expect(permissionsService.getUserPermissions).not.toHaveBeenCalled()
  })

  it.each([
    ['the server cannot be loaded', 'server'],
    ['the permissions cannot be loaded (not a member)', 'permissions'],
  ])('goes to the chat when %s', async (_, failing) => {
    const error = new ApiError(400, 'No access')
    if (failing == 'server') serverService.getServerById.mockRejectedValueOnce(error)
    else permissionsService.getUserPermissions.mockRejectedValueOnce(error)

    await router.push('/settings/server/A/roles')

    expect(router.currentRoute.value.name).toBe('chat')
  })

  it('does not keep the permissions of a previous server (admin in A, nothing in B)', async () => {
    permissionsService.getUserPermissions.mockImplementation(async (id: string) =>
      id == 'A' ? [ServerPermissionType.ModifyRoles, ServerPermissionType.AddMembers] : []
    )

    await router.push('/settings/server/A/profile')
    expect(serverInfoStore().serverPermissions).toHaveLength(2)

    await router.push('/chat')
    await router.push('/settings/server/B/profile')

    expect(serverInfoStore().currentServer?.id).toBe('B')
    expect(serverInfoStore().serverPermissions).toEqual([])
  })

  it('does not keep the permissions of a previous server when the new ones fail', async () => {
    permissionsService.getUserPermissions.mockResolvedValueOnce([ServerPermissionType.ModifyRoles])
    await router.push('/settings/server/A/profile')
    await router.push('/chat')
    permissionsService.getUserPermissions.mockRejectedValueOnce(new ApiError(400, 'No access'))

    await router.push('/settings/server/B/profile')

    expect(router.currentRoute.value.name).toBe('chat')
    expect(serverInfoStore().serverPermissions).toEqual([])
  })
})
