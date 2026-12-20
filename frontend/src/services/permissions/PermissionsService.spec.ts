import { describe, it, expect, vi, beforeEach } from 'vitest'
import PermissionsService from '@/services/permissions/PermissionsService'
import { ServerPermissionType, type PageRequest } from '@/types'

const api = vi.hoisted(() => ({
  get: vi.fn(),
  post: vi.fn(),
  put: vi.fn(),
  deleteHTTP: vi.fn(),
}))
vi.mock('@/services/common/api/ApiService', () => api)

const pageRequest: PageRequest = { next: null, descending: true, pageSize: 10, sortBy: 'name' }

describe('PermissionsService', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    api.get.mockResolvedValue('get-result')
    api.post.mockResolvedValue('post-result')
    api.put.mockResolvedValue('put-result')
    api.deleteHTTP.mockResolvedValue(undefined)
  })

  it('getUserPermissions: permissions of the user in that server', async () => {
    api.get.mockResolvedValueOnce([ServerPermissionType.SendMessages])

    const result = await PermissionsService.getUserPermissions('s1')

    expect(api.get).toHaveBeenCalledExactlyOnceWith('chatServers/s1/permissions')
    expect(result).toEqual([ServerPermissionType.SendMessages])
  })

  it('getUserPermissions asks for each server separately', async () => {
    await PermissionsService.getUserPermissions('A')
    await PermissionsService.getUserPermissions('B')

    expect(api.get.mock.calls).toEqual([
      ['chatServers/A/permissions'],
      ['chatServers/B/permissions'],
    ])
  })

  it('getUserPermissions propagates the errors (e.g. not a member)', async () => {
    api.get.mockRejectedValueOnce(new Error('400'))

    await expect(PermissionsService.getUserPermissions('s1')).rejects.toThrow('400')
  })

  it('createServerRole', async () => {
    expect(await PermissionsService.createServerRole({ name: 'Mods' }, 's1')).toBe('post-result')
    expect(api.post).toHaveBeenCalledWith('chatServers/s1/roles', { name: 'Mods' })
  })

  it('updateServerRole', async () => {
    expect(await PermissionsService.updateServerRole({ name: 'New' }, 's1', 'r1')).toBe(
      'put-result'
    )
    expect(api.put).toHaveBeenCalledWith('chatServers/s1/roles/r1', { name: 'New' })
  })

  it('deleteServerRole', async () => {
    await PermissionsService.deleteServerRole('s1', 'r1')
    expect(api.deleteHTTP).toHaveBeenCalledWith('chatServers/s1/roles/r1')
  })

  it('getServerRole', async () => {
    expect(await PermissionsService.getServerRole('s1', 'r1')).toBe('get-result')
    expect(api.get).toHaveBeenCalledWith('chatServers/s1/roles/r1')
  })

  it('getServerRoles', async () => {
    await PermissionsService.getServerRoles(pageRequest, 's1')
    expect(api.get).toHaveBeenCalledWith('chatServers/s1/roles', pageRequest)
  })

  it('addMemberToRole', async () => {
    await PermissionsService.addMemberToRole('s1', 'r1', 'm1')
    expect(api.put).toHaveBeenCalledWith('chatServers/s1/roles/r1/members/m1')
  })

  it('removeMemberFromRole', async () => {
    await PermissionsService.removeMemberFromRole('s1', 'r1', 'm1')
    expect(api.deleteHTTP).toHaveBeenCalledWith('chatServers/s1/roles/r1/members/m1')
  })

  it('getMembersInRole', async () => {
    await PermissionsService.getMembersInRole('s1', 'r1', pageRequest)
    expect(api.get).toHaveBeenCalledWith('chatServers/s1/roles/r1/members', pageRequest)
  })

  it('getMembersNotInRole', async () => {
    await PermissionsService.getMembersNotInRole('s1', 'r1', pageRequest)
    expect(api.get).toHaveBeenCalledWith('chatServers/s1/roles/r1/nonMembers', pageRequest)
  })

  it('getRolePermissions', async () => {
    await PermissionsService.getRolePermissions('s1', 'r1')
    expect(api.get).toHaveBeenCalledWith('chatServers/s1/roles/r1/permissions')
  })

  it('updateRolePermissions', async () => {
    const request = {
      addPermissions: [ServerPermissionType.SendMessages],
      removePermissions: [ServerPermissionType.AddMembers],
    }
    await PermissionsService.updateRolePermissions(request, 's1', 'r1')
    expect(api.post).toHaveBeenCalledWith('chatServers/s1/roles/r1/permissions', request)
  })
})
