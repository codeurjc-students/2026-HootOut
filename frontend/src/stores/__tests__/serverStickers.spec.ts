import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { SERVER_STICKERS_MAX_AGE_MS, serverStickersStore } from '@/stores/serverStickers'
import { serverSticker } from '@/test-utils/serverStickers'

const service = vi.hoisted(() => ({
  getServerStickers: vi.fn(),
  createServerSticker: vi.fn(),
  updateServerSticker: vi.fn(),
  deleteServerSticker: vi.fn(),
}))
vi.mock('@/services/serverSticker/ServerStickerService', () => ({ default: service }))

describe('serverStickers store', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    setActivePinia(createPinia())
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('has no stickers for a server that was not loaded', () => {
    expect(serverStickersStore().getStickers('s1')).toEqual([])
  })

  it('loads the stickers of a server and keeps them per server', async () => {
    service.getServerStickers.mockImplementation(async (id: string) => [serverSticker(`${id}-e`)])
    const store = serverStickersStore()

    await store.loadStickers('s1')
    await store.loadStickers('s2')

    expect(store.getStickers('s1').map((x) => x.id)).toEqual(['s1-e'])
    expect(store.getStickers('s2').map((x) => x.id)).toEqual(['s2-e'])
  })

  it('does not ask again while the stickers are recent, unless forced', async () => {
    service.getServerStickers.mockResolvedValue([serverSticker('e1')])
    const store = serverStickersStore()

    await store.loadStickers('s1')
    await store.loadStickers('s1')
    expect(service.getServerStickers).toHaveBeenCalledTimes(1)

    await store.loadStickers('s1', true)
    expect(service.getServerStickers).toHaveBeenCalledTimes(2)
  })

  it('asks again when the signed URLs are about to expire', async () => {
    vi.useFakeTimers()
    service.getServerStickers.mockResolvedValue([serverSticker('e1')])
    const store = serverStickersStore()

    await store.loadStickers('s1')
    vi.advanceTimersByTime(SERVER_STICKERS_MAX_AGE_MS + 1)
    await store.loadStickers('s1')

    expect(service.getServerStickers).toHaveBeenCalledTimes(2)
    expect(SERVER_STICKERS_MAX_AGE_MS).toBeLessThan(60 * 60 * 1000)
  })

  it('reuses a request in flight', async () => {
    let resolve!: (value: unknown) => void
    service.getServerStickers.mockReturnValue(new Promise((r) => (resolve = r)))
    const store = serverStickersStore()

    const first = store.loadStickers('s1')
    const second = store.loadStickers('s1', true)
    resolve([serverSticker('e1')])

    expect(await first).toEqual(await second)
    expect(service.getServerStickers).toHaveBeenCalledTimes(1)
  })

  it('a failed request can be repeated', async () => {
    service.getServerStickers.mockRejectedValueOnce(new Error('500'))
    service.getServerStickers.mockResolvedValueOnce([serverSticker('e1')])
    const store = serverStickersStore()

    await expect(store.loadStickers('s1')).rejects.toThrow('500')
    await store.loadStickers('s1')

    expect(store.getStickers('s1')).toHaveLength(1)
  })

  it('createSticker adds the new sticker at the end', async () => {
    service.getServerStickers.mockResolvedValue([serverSticker('e1')])
    service.createServerSticker.mockResolvedValue(serverSticker('e2', 'hoot'))
    const store = serverStickersStore()
    await store.loadStickers('s1')

    const created = await store.createSticker('s1', 'hoot', 'f2')

    expect(service.createServerSticker).toHaveBeenCalledWith(
      { name: 'hoot', mediaFileId: 'f2' },
      's1'
    )
    expect(created.id).toBe('e2')
    expect(store.getStickers('s1').map((x) => x.id)).toEqual(['e1', 'e2'])
  })

  it('createSticker in a server that was not loaded keeps it', async () => {
    service.createServerSticker.mockResolvedValue(serverSticker('e1'))
    const store = serverStickersStore()

    await store.createSticker('s1', 'e1', 'f1')

    expect(store.getStickers('s1').map((x) => x.id)).toEqual(['e1'])
  })

  it('renameSticker replaces the sticker in its place', async () => {
    service.getServerStickers.mockResolvedValue([
      serverSticker('e1'),
      serverSticker('e2'),
      serverSticker('e3'),
    ])
    service.updateServerSticker.mockResolvedValue(serverSticker('e2', 'renamed'))
    const store = serverStickersStore()
    await store.loadStickers('s1')

    await store.renameSticker('s1', 'e2', 'renamed')

    expect(service.updateServerSticker).toHaveBeenCalledWith({ name: 'renamed' }, 's1', 'e2')
    expect(store.getStickers('s1').map((x) => x.name)).toEqual(['e1', 'renamed', 'e3'])
  })

  it('deleteSticker removes it', async () => {
    service.getServerStickers.mockResolvedValue([serverSticker('e1'), serverSticker('e2')])
    const store = serverStickersStore()
    await store.loadStickers('s1')

    await store.deleteSticker('s1', 'e1')

    expect(service.deleteServerSticker).toHaveBeenCalledWith('s1', 'e1')
    expect(store.getStickers('s1').map((x) => x.id)).toEqual(['e2'])
  })

  it('keeps the stickers when the API rejects a change', async () => {
    service.getServerStickers.mockResolvedValue([serverSticker('e1')])
    service.deleteServerSticker.mockRejectedValue(new Error('403'))
    service.updateServerSticker.mockRejectedValue(new Error('403'))
    const store = serverStickersStore()
    await store.loadStickers('s1')

    await expect(store.deleteSticker('s1', 'e1')).rejects.toThrow('403')
    await expect(store.renameSticker('s1', 'e1', 'other')).rejects.toThrow('403')

    expect(store.getStickers('s1').map((x) => x.name)).toEqual(['e1'])
  })

  it('clear forgets every server', async () => {
    service.getServerStickers.mockResolvedValue([serverSticker('e1')])
    const store = serverStickersStore()
    await store.loadStickers('s1')

    store.clear()

    expect(store.getStickers('s1')).toEqual([])
  })
})
