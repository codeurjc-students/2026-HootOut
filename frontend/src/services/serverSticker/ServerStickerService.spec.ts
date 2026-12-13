import { describe, it, expect, vi, beforeEach } from 'vitest'
import ServerStickerService from '@/services/serverSticker/ServerStickerService'

const api = vi.hoisted(() => ({
  get: vi.fn(),
  post: vi.fn(),
  put: vi.fn(),
  deleteHTTP: vi.fn(),
}))
vi.mock('@/services/common/api/ApiService', () => api)

describe('ServerStickerService', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    api.get.mockResolvedValue('get-result')
    api.post.mockResolvedValue('post-result')
    api.put.mockResolvedValue('put-result')
    api.deleteHTTP.mockResolvedValue(undefined)
  })

  it('getServerStickers', async () => {
    expect(await ServerStickerService.getServerStickers('s1')).toBe('get-result')
    expect(api.get).toHaveBeenCalledExactlyOnceWith('serverSticker/s1/stickers')
  })

  it('createServerSticker', async () => {
    const request = { name: 'hoot', mediaFileId: 'f1' }
    expect(await ServerStickerService.createServerSticker(request, 's1')).toBe('post-result')
    expect(api.post).toHaveBeenCalledExactlyOnceWith('serverSticker/s1/sticker', request)
  })

  it('updateServerSticker', async () => {
    expect(await ServerStickerService.updateServerSticker({ name: 'owl' }, 's1', 'e1')).toBe(
      'put-result'
    )
    expect(api.put).toHaveBeenCalledExactlyOnceWith('serverSticker/s1/sticker/e1', { name: 'owl' })
  })

  it('deleteServerSticker', async () => {
    await ServerStickerService.deleteServerSticker('s1', 'e1')
    expect(api.deleteHTTP).toHaveBeenCalledExactlyOnceWith('serverSticker/s1/sticker/e1')
  })

  it('propagates the errors', async () => {
    api.post.mockRejectedValueOnce(new Error('403'))
    await expect(
      ServerStickerService.createServerSticker({ name: 'hoot', mediaFileId: 'f1' }, 's1')
    ).rejects.toThrow('403')
  })
})
