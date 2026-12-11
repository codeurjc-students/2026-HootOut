import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { SERVER_EMOJIS_MAX_AGE_MS, serverEmojisStore } from '@/stores/serverEmojis'
import { serverEmoji } from '@/test-utils/serverEmojis'

const service = vi.hoisted(() => ({
  getServerEmojis: vi.fn(),
  createServerEmoji: vi.fn(),
  updateServerEmoji: vi.fn(),
  deleteServerEmoji: vi.fn(),
}))
vi.mock('@/services/serverEmoji/ServerEmojiService', () => ({ default: service }))

describe('serverEmojis store', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    setActivePinia(createPinia())
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('has no emojis for a server that was not loaded', () => {
    expect(serverEmojisStore().getEmojis('s1')).toEqual([])
  })

  it('loads the emojis of a server and keeps them per server', async () => {
    service.getServerEmojis.mockImplementation(async (id: string) => [serverEmoji(`${id}-e`)])
    const store = serverEmojisStore()

    await store.loadEmojis('s1')
    await store.loadEmojis('s2')

    expect(store.getEmojis('s1').map((x) => x.id)).toEqual(['s1-e'])
    expect(store.getEmojis('s2').map((x) => x.id)).toEqual(['s2-e'])
  })

  it('does not ask again while the emojis are recent, unless forced', async () => {
    service.getServerEmojis.mockResolvedValue([serverEmoji('e1')])
    const store = serverEmojisStore()

    await store.loadEmojis('s1')
    await store.loadEmojis('s1')
    expect(service.getServerEmojis).toHaveBeenCalledTimes(1)

    await store.loadEmojis('s1', true)
    expect(service.getServerEmojis).toHaveBeenCalledTimes(2)
  })

  it('asks again when the signed URLs are about to expire', async () => {
    vi.useFakeTimers()
    service.getServerEmojis.mockResolvedValue([serverEmoji('e1')])
    const store = serverEmojisStore()

    await store.loadEmojis('s1')
    vi.advanceTimersByTime(SERVER_EMOJIS_MAX_AGE_MS + 1)
    await store.loadEmojis('s1')

    expect(service.getServerEmojis).toHaveBeenCalledTimes(2)
    expect(SERVER_EMOJIS_MAX_AGE_MS).toBeLessThan(60 * 60 * 1000)
  })

  it('reuses a request in flight', async () => {
    let resolve!: (value: unknown) => void
    service.getServerEmojis.mockReturnValue(new Promise((r) => (resolve = r)))
    const store = serverEmojisStore()

    const first = store.loadEmojis('s1')
    const second = store.loadEmojis('s1', true)
    resolve([serverEmoji('e1')])

    expect(await first).toEqual(await second)
    expect(service.getServerEmojis).toHaveBeenCalledTimes(1)
  })

  it('a failed request can be repeated', async () => {
    service.getServerEmojis.mockRejectedValueOnce(new Error('500'))
    service.getServerEmojis.mockResolvedValueOnce([serverEmoji('e1')])
    const store = serverEmojisStore()

    await expect(store.loadEmojis('s1')).rejects.toThrow('500')
    await store.loadEmojis('s1')

    expect(store.getEmojis('s1')).toHaveLength(1)
  })

  it('createEmoji adds the new emoji at the end', async () => {
    service.getServerEmojis.mockResolvedValue([serverEmoji('e1')])
    service.createServerEmoji.mockResolvedValue(serverEmoji('e2', 'hoot'))
    const store = serverEmojisStore()
    await store.loadEmojis('s1')

    const created = await store.createEmoji('s1', 'hoot', 'f2')

    expect(service.createServerEmoji).toHaveBeenCalledWith(
      { name: 'hoot', mediaFileId: 'f2' },
      's1'
    )
    expect(created.id).toBe('e2')
    expect(store.getEmojis('s1').map((x) => x.id)).toEqual(['e1', 'e2'])
  })

  it('createEmoji in a server that was not loaded keeps it', async () => {
    service.createServerEmoji.mockResolvedValue(serverEmoji('e1'))
    const store = serverEmojisStore()

    await store.createEmoji('s1', 'e1', 'f1')

    expect(store.getEmojis('s1').map((x) => x.id)).toEqual(['e1'])
  })

  it('renameEmoji replaces the emoji in its place', async () => {
    service.getServerEmojis.mockResolvedValue([
      serverEmoji('e1'),
      serverEmoji('e2'),
      serverEmoji('e3'),
    ])
    service.updateServerEmoji.mockResolvedValue(serverEmoji('e2', 'renamed'))
    const store = serverEmojisStore()
    await store.loadEmojis('s1')

    await store.renameEmoji('s1', 'e2', 'renamed')

    expect(service.updateServerEmoji).toHaveBeenCalledWith({ name: 'renamed' }, 's1', 'e2')
    expect(store.getEmojis('s1').map((x) => x.name)).toEqual(['e1', 'renamed', 'e3'])
  })

  it('deleteEmoji removes it', async () => {
    service.getServerEmojis.mockResolvedValue([serverEmoji('e1'), serverEmoji('e2')])
    const store = serverEmojisStore()
    await store.loadEmojis('s1')

    await store.deleteEmoji('s1', 'e1')

    expect(service.deleteServerEmoji).toHaveBeenCalledWith('s1', 'e1')
    expect(store.getEmojis('s1').map((x) => x.id)).toEqual(['e2'])
  })

  it('keeps the emojis when the API rejects a change', async () => {
    service.getServerEmojis.mockResolvedValue([serverEmoji('e1')])
    service.deleteServerEmoji.mockRejectedValue(new Error('403'))
    service.updateServerEmoji.mockRejectedValue(new Error('403'))
    const store = serverEmojisStore()
    await store.loadEmojis('s1')

    await expect(store.deleteEmoji('s1', 'e1')).rejects.toThrow('403')
    await expect(store.renameEmoji('s1', 'e1', 'other')).rejects.toThrow('403')

    expect(store.getEmojis('s1').map((x) => x.name)).toEqual(['e1'])
  })

  it('clear forgets every server', async () => {
    service.getServerEmojis.mockResolvedValue([serverEmoji('e1')])
    const store = serverEmojisStore()
    await store.loadEmojis('s1')

    store.clear()

    expect(store.getEmojis('s1')).toEqual([])
  })
})
