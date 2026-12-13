import { describe, it, expect, vi, beforeEach } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { PICKER_REFRESH_MS } from '@/composables/useConversationEmojis'
import { useConversationStickers } from '@/composables/useConversationStickers'
import { conversationStore } from '@/stores/conversation'
import { serverInfoStore } from '@/stores/serverInfo'
import { serverSticker } from '@/test-utils/serverStickers'

const service = vi.hoisted(() => ({ getServerStickers: vi.fn() }))
vi.mock('@/services/serverSticker/ServerStickerService', () => ({ default: service }))

function openChannel(serverId = 's1', conversationId = 'conv-1') {
  const serverInfo = serverInfoStore()
  serverInfo.currentServer = { id: serverId, name: `Server ${serverId}` } as never
  serverInfo.currentChatChannel = {
    id: `ch-${serverId}`,
    chatConversationId: conversationId,
  } as never
  conversationStore().currentConversationId = conversationId
}

describe('useConversationStickers', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    setActivePinia(createPinia())
    service.getServerStickers.mockImplementation(async (id: string) => [
      serverSticker(`${id}-s`, `${id}_sticker`, id),
    ])
  })

  it('in a channel, gives the stickers and the name of its server', async () => {
    openChannel('s1')

    const { stickers, serverName, canUse } = useConversationStickers()
    await flushPromises()

    expect(canUse.value).toBe(true)
    expect(service.getServerStickers).toHaveBeenCalledWith('s1')
    expect(stickers.value.map((x) => x.name)).toEqual(['s1_sticker'])
    expect(serverName.value).toBe('Server s1')
  })

  it('in a direct conversation, gives none and asks for nothing', async () => {
    serverInfoStore().currentServer = { id: 's1', name: 'Server s1' } as never
    // The last channel opened is another conversation
    serverInfoStore().currentChatChannel = { id: 'ch1', chatConversationId: 'conv-1' } as never
    conversationStore().currentConversationId = 'dm-1'

    const { stickers, serverName, canUse } = useConversationStickers()
    await flushPromises()

    expect(canUse.value).toBe(false)
    expect(service.getServerStickers).not.toHaveBeenCalled()
    expect(stickers.value).toEqual([])
    expect(serverName.value).toBeUndefined()
  })

  it('loads the stickers of the new server when the channel changes to another server', async () => {
    openChannel('s1', 'conv-1')
    const { stickers } = useConversationStickers()
    await flushPromises()

    openChannel('s2', 'conv-2')
    await flushPromises()

    expect(service.getServerStickers).toHaveBeenLastCalledWith('s2')
    expect(stickers.value.map((x) => x.name)).toEqual(['s2_sticker'])
  })

  it('a failed request leaves no stickers and no error', async () => {
    service.getServerStickers.mockRejectedValue(new Error('500'))
    openChannel('s1')

    const { stickers } = useConversationStickers()
    await flushPromises()

    expect(stickers.value).toEqual([])
  })

  it('refresh does not ask again right after loading them', async () => {
    openChannel('s1')
    const { refresh } = useConversationStickers()
    await flushPromises()

    refresh()
    await flushPromises()

    expect(service.getServerStickers).toHaveBeenCalledTimes(1)
  })

  it('refresh asks again when they were loaded a while ago, and gets the new ones', async () => {
    const now = vi.spyOn(Date, 'now').mockReturnValue(1_000_000)
    openChannel('s1')
    const { stickers, refresh } = useConversationStickers()
    await flushPromises()

    // Another member added a sticker
    service.getServerStickers.mockResolvedValue([
      serverSticker('s1-s', 's1_sticker', 's1'),
      serverSticker('s1-new', 'new_one', 's1'),
    ])
    now.mockReturnValue(1_000_000 + PICKER_REFRESH_MS + 1)
    refresh()
    await flushPromises()

    expect(service.getServerStickers).toHaveBeenCalledTimes(2)
    expect(stickers.value.map((x) => x.name)).toEqual(['s1_sticker', 'new_one'])
    now.mockRestore()
  })

  it('is loading until the stickers of the server arrive', async () => {
    let resolve!: (value: unknown) => void
    service.getServerStickers.mockReturnValue(new Promise((res) => (resolve = res)))
    openChannel('s1')

    const { loading } = useConversationStickers()
    await flushPromises()
    expect(loading.value).toBe(true)

    resolve([])
    await flushPromises()
    expect(loading.value).toBe(false)
  })
})
