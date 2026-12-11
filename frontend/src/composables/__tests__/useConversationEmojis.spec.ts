import { describe, it, expect, vi, beforeEach } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { PICKER_REFRESH_MS, useConversationEmojis } from '@/composables/useConversationEmojis'
import { conversationStore } from '@/stores/conversation'
import { serverInfoStore } from '@/stores/serverInfo'
import { serverEmoji } from '@/test-utils/serverEmojis'

const service = vi.hoisted(() => ({ getServerEmojis: vi.fn() }))
vi.mock('@/services/serverEmoji/ServerEmojiService', () => ({ default: service }))

function openChannel(serverId = 's1', conversationId = 'conv-1') {
  const serverInfo = serverInfoStore()
  serverInfo.currentServer = { id: serverId, name: `Server ${serverId}` } as never
  serverInfo.currentChatChannel = {
    id: `ch-${serverId}`,
    chatConversationId: conversationId,
  } as never
  conversationStore().currentConversationId = conversationId
}

describe('useConversationEmojis', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    setActivePinia(createPinia())
    service.getServerEmojis.mockImplementation(async (id: string) => [
      serverEmoji(`${id}-e`, `${id}_emoji`, id),
    ])
  })

  it('in a channel, gives the emojis and the name of its server', async () => {
    openChannel('s1')

    const { emojis, serverName } = useConversationEmojis()
    await flushPromises()

    expect(service.getServerEmojis).toHaveBeenCalledWith('s1')
    expect(emojis.value.map((x) => x.name)).toEqual(['s1_emoji'])
    expect(serverName.value).toBe('Server s1')
  })

  it('in a direct conversation, gives none and asks for nothing', async () => {
    serverInfoStore().currentServer = { id: 's1', name: 'Server s1' } as never
    // The last channel opened is another conversation
    serverInfoStore().currentChatChannel = { id: 'ch1', chatConversationId: 'conv-1' } as never
    conversationStore().currentConversationId = 'dm-1'

    const { emojis, serverName } = useConversationEmojis()
    await flushPromises()

    expect(service.getServerEmojis).not.toHaveBeenCalled()
    expect(emojis.value).toEqual([])
    expect(serverName.value).toBeUndefined()
  })

  it('loads the emojis of the new server when the channel changes to another server', async () => {
    openChannel('s1', 'conv-1')
    const { emojis } = useConversationEmojis()
    await flushPromises()

    openChannel('s2', 'conv-2')
    await flushPromises()

    expect(service.getServerEmojis).toHaveBeenLastCalledWith('s2')
    expect(emojis.value.map((x) => x.name)).toEqual(['s2_emoji'])
  })

  it('a failed request leaves no emojis and no error', async () => {
    service.getServerEmojis.mockRejectedValue(new Error('500'))
    openChannel('s1')

    const { emojis } = useConversationEmojis()
    await flushPromises()

    expect(emojis.value).toEqual([])
  })

  it('refresh does not ask again right after loading them', async () => {
    openChannel('s1')
    const { refresh } = useConversationEmojis()
    await flushPromises()

    refresh()
    await flushPromises()

    expect(service.getServerEmojis).toHaveBeenCalledTimes(1)
  })

  it('refresh asks again when they were loaded a while ago, and gets the new ones', async () => {
    const now = vi.spyOn(Date, 'now').mockReturnValue(1_000_000)
    openChannel('s1')
    const { emojis, refresh } = useConversationEmojis()
    await flushPromises()

    // Another member added an emoji
    service.getServerEmojis.mockResolvedValue([
      serverEmoji('s1-e', 's1_emoji', 's1'),
      serverEmoji('s1-new', 'new_one', 's1'),
    ])
    now.mockReturnValue(1_000_000 + PICKER_REFRESH_MS + 1)
    refresh()
    await flushPromises()

    expect(service.getServerEmojis).toHaveBeenCalledTimes(2)
    expect(emojis.value.map((x) => x.name)).toEqual(['s1_emoji', 'new_one'])
    now.mockRestore()
  })
})
