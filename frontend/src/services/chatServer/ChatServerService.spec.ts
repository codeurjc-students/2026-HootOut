import { describe, it, expect, vi, beforeEach } from 'vitest'
import ChatServerService from '@/services/chatServer/ChatServerService'
import type { ServerMember } from '@/types'

const api = vi.hoisted(() => ({
  get: vi.fn(),
  post: vi.fn(),
  put: vi.fn(),
  deleteHTTP: vi.fn(),
}))
vi.mock('@/services/common/api/ApiService', () => api)

const member = {
  id: 'member-1',
  userId: 'user-1',
  username: 'user',
  createdAt: '2026-11-05T10:42:00Z',
} as ServerMember

describe('ChatServerService.kickMemberFromServer', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    api.deleteHTTP.mockResolvedValue(undefined)
  })

  it('deletes the membership (its id, not the id of the user) of that server', async () => {
    await ChatServerService.kickMemberFromServer('s1', member)

    expect(api.deleteHTTP).toHaveBeenCalledExactlyOnceWith('chatservers/s1/members/member-1')
  })

  it('resolves without a value', async () => {
    await expect(ChatServerService.kickMemberFromServer('s1', member)).resolves.toBeUndefined()
  })

  it('propagates the errors (e.g. 403 without KickMembers)', async () => {
    api.deleteHTTP.mockRejectedValueOnce(new Error('403'))

    await expect(ChatServerService.kickMemberFromServer('s1', member)).rejects.toThrow('403')
  })
})

describe('ChatServerService.updateServer', () => {
  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('puts the new name and picture of that server and returns the updated server', async () => {
    const updated = { id: 's1', name: 'Renamed' }
    api.put.mockResolvedValueOnce(updated)

    const result = await ChatServerService.updateChatServer('s1', {
      name: 'Renamed',
      profilePictureId: 'file-1',
    })

    expect(api.put).toHaveBeenCalledExactlyOnceWith('chatServers/s1', {
      name: 'Renamed',
      profilePictureId: 'file-1',
    })
    expect(result).toBe(updated)
  })

  it('sends only the name when the picture does not change', async () => {
    api.put.mockResolvedValueOnce({ id: 's1', name: 'Renamed' })

    await ChatServerService.updateChatServer('s1', { name: 'Renamed' })

    expect(api.put).toHaveBeenCalledExactlyOnceWith('chatServers/s1', { name: 'Renamed' })
  })

  it('propagates the errors (e.g. 403 without ModifyServer)', async () => {
    api.put.mockRejectedValueOnce(new Error('403'))

    await expect(ChatServerService.updateChatServer('s1', { name: 'Renamed' })).rejects.toThrow(
      '403'
    )
  })
})
