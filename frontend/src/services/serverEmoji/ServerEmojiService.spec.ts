import { describe, it, expect, vi, beforeEach } from 'vitest'
import ServerEmojiService from '@/services/serverEmoji/ServerEmojiService'

const api = vi.hoisted(() => ({
  get: vi.fn(),
  post: vi.fn(),
  put: vi.fn(),
  deleteHTTP: vi.fn(),
}))
vi.mock('@/services/common/api/ApiService', () => api)

describe('ServerEmojiService', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    api.get.mockResolvedValue('get-result')
    api.post.mockResolvedValue('post-result')
    api.put.mockResolvedValue('put-result')
    api.deleteHTTP.mockResolvedValue(undefined)
  })

  it('getServerEmojis', async () => {
    expect(await ServerEmojiService.getServerEmojis('s1')).toBe('get-result')
    expect(api.get).toHaveBeenCalledExactlyOnceWith('chatServers/s1/emojis')
  })

  it('createServerEmoji', async () => {
    const request = { name: 'hoot', mediaFileId: 'f1' }
    expect(await ServerEmojiService.createServerEmoji(request, 's1')).toBe('post-result')
    expect(api.post).toHaveBeenCalledExactlyOnceWith('chatServers/s1/emojis', request)
  })

  it('updateServerEmoji', async () => {
    expect(await ServerEmojiService.updateServerEmoji({ name: 'owl' }, 's1', 'e1')).toBe(
      'put-result'
    )
    expect(api.put).toHaveBeenCalledExactlyOnceWith('chatServers/s1/emojis/e1', { name: 'owl' })
  })

  it('deleteServerEmoji', async () => {
    await ServerEmojiService.deleteServerEmoji('s1', 'e1')
    expect(api.deleteHTTP).toHaveBeenCalledExactlyOnceWith('chatServers/s1/emojis/e1')
  })

  it('propagates the errors', async () => {
    api.post.mockRejectedValueOnce(new Error('403'))
    await expect(
      ServerEmojiService.createServerEmoji({ name: 'hoot', mediaFileId: 'f1' }, 's1')
    ).rejects.toThrow('403')
  })
})
