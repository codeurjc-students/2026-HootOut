import { describe, it, expect, vi, beforeEach } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { serverInfoStore } from '@/stores/serverInfo'
import { conversationStore } from '@/stores/conversation'
import {
  ApiError,
  ServerPermissionType,
  type ChatChannel,
  type ChatMessage,
  type ChatServer,
  type PageResult,
} from '@/types'

// ---------- mocks ----------

const mocks = vi.hoisted(() => ({
  serverService: { getServers: vi.fn(), getServerById: vi.fn() },
  permissionsService: { getUserPermissions: vi.fn() },
  channelService: { getChannelsByServerId: vi.fn() },
  messageService: { getMessagesByConversationId: vi.fn() },
  ws: { subscribe: vi.fn(), unsubscribe: vi.fn(), addPendingSubscription: vi.fn() },
}))

vi.mock('@/services/chatServer/ChatServerService', () => ({ default: mocks.serverService }))
vi.mock('@/services/chatChannel/ChatChannelService', () => ({ default: mocks.channelService }))
vi.mock('@/services/permissions/PermissionsService', () => ({
  default: mocks.permissionsService,
}))
vi.mock('@/services/chatMessage/ChatMessageService', () => ({ default: mocks.messageService }))
vi.mock('@/services/common/websocketsMessage/WebSocketsMessageService', () => ({
  default: mocks.ws,
}))

const { serverService, permissionsService, channelService, messageService, ws } = mocks

// ---------- helpers ----------

// Each channel has its own conversation, with the id "conversation-<channel id>"
function channel(id: string): ChatChannel {
  return {
    id,
    name: id,
    chatConversationId: `conversation-${id}`,
    createdAt: '',
    modifiedAt: '',
    serverId: '',
  }
}

const general = channel('general')
const random = channel('random')

function chatMessage(id: string): ChatMessage {
  return { id, content: `message ${id}` } as ChatMessage
}

function page<T>(items: T[], next: string | null = null): PageResult<T> {
  return { items, next, total: items.length, pageSize: 20 }
}

function deferred<T>() {
  let resolve!: (value: T) => void
  const promise = new Promise<T>((res) => {
    resolve = res
  })
  return { promise, resolve }
}

// Store with the current server and its channels, optionally with one of them open
async function storeWithServer(
  channels: ChatChannel[] = [general, random],
  openChannelId?: string
) {
  const store = serverInfoStore()
  await store.setCurrentServerSettings({
    id: 's1',
    name: 'My Server',
    channels,
    createdAt: '',
    modifiedAt: '',
  })
  store.setServerChannels(channels)
  if (openChannelId) {
    messageService.getMessagesByConversationId.mockResolvedValueOnce(page([chatMessage('m1')]))
    await store.selectChannel(openChannelId)
  }
  vi.clearAllMocks()
  return store
}

// ---------- tests ----------

describe('serverInfoStore', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    vi.resetAllMocks()
    permissionsService.getUserPermissions.mockResolvedValue([ServerPermissionType.SendMessages])
  })

  describe('initial state', () => {
    it('starts empty', () => {
      const store = serverInfoStore()

      expect(store.currentChatChannel).toBeUndefined()
      expect(store.currentServer).toBeUndefined()
      expect(store.channels).toEqual([])
      expect(store.servers).toEqual([])
      expect(store.serverPermissions).toEqual([])
    })
  })

  describe('channels', () => {
    it('adds a new channel and returns true', () => {
      const store = serverInfoStore()

      expect(store.addNewChannel(general)).toBe(true)
      expect(store.channels).toEqual([general])
    })

    it('does not add the same channel twice', () => {
      const store = serverInfoStore()
      store.addNewChannel(general)

      expect(store.addNewChannel(general)).toBe(false)
      expect(store.channels).toHaveLength(1)
    })

    it('does not touch the pending messages of the conversation when adding a channel', () => {
      const store = serverInfoStore()

      store.addNewChannel(general)

      expect(conversationStore().pendingMessages).toEqual({})
    })

    it('adds all the channels of a server', () => {
      const store = serverInfoStore()

      store.setServerChannels([general, random])

      expect(store.channels).toEqual([general, random])
    })

    it('sets the current channel', () => {
      const store = serverInfoStore()

      store.setCurrentChatChannel(general)
      expect(store.currentChatChannel).toEqual(general)

      store.setCurrentChatChannel(undefined)
      expect(store.currentChatChannel).toBeUndefined()
    })
  })

  describe('selectChannel', () => {
    it('does nothing for a channel that is not in the list', async () => {
      const store = await storeWithServer([general])

      await store.selectChannel('unknown')

      expect(store.currentChatChannel).toBeUndefined()
      expect(ws.subscribe).not.toHaveBeenCalled()
      expect(messageService.getMessagesByConversationId).not.toHaveBeenCalled()
    })

    it('opens the channel and selects its conversation', async () => {
      const store = await storeWithServer()
      messageService.getMessagesByConversationId.mockResolvedValueOnce(page([chatMessage('m1')]))

      await store.selectChannel('random')

      expect(store.currentChatChannel).toEqual(random)
      expect(conversationStore().currentConversationId).toBe('conversation-random')
      expect(ws.subscribe).toHaveBeenCalledWith('conversation-random', expect.any(Function))
      expect(messageService.getMessagesByConversationId).toHaveBeenCalledWith('conversation-random')
    })

    it('marks the channel as open straight away, before its messages are loaded', async () => {
      const request = deferred<PageResult<ChatMessage>>()
      messageService.getMessagesByConversationId.mockReturnValueOnce(request.promise)
      const store = await storeWithServer()

      const selecting = store.selectChannel('general')
      expect(store.currentChatChannel).toEqual(general)

      request.resolve(page([chatMessage('m1')]))
      await selecting
    })

    it('finishes once the messages of the conversation are loaded', async () => {
      const request = deferred<PageResult<ChatMessage>>()
      messageService.getMessagesByConversationId.mockReturnValueOnce(request.promise)
      const store = await storeWithServer()
      const finished = vi.fn()

      const selecting = store.selectChannel('general').then(finished)
      // Lets every pending promise settle: only the messages request is still waiting
      await new Promise((resolve) => setTimeout(resolve, 0))
      expect(finished).not.toHaveBeenCalled()

      request.resolve(page([chatMessage('m1')]))
      await selecting
      expect(conversationStore().currentMessages).toEqual([chatMessage('m1')])
    })

    it('rejects when the messages cannot be loaded', async () => {
      messageService.getMessagesByConversationId.mockRejectedValueOnce(new Error('500'))
      const store = await storeWithServer()

      await expect(store.selectChannel('general')).rejects.toThrow('500')
    })

    it('keeps the last selected channel and its messages', async () => {
      const generalRequest = deferred<PageResult<ChatMessage>>()
      const randomRequest = deferred<PageResult<ChatMessage>>()
      messageService.getMessagesByConversationId
        .mockReturnValueOnce(generalRequest.promise)
        .mockReturnValueOnce(randomRequest.promise)
      const store = await storeWithServer()

      const selectingGeneral = store.selectChannel('general')
      const selectingRandom = store.selectChannel('random')
      randomRequest.resolve(page([chatMessage('r1')]))
      await selectingRandom
      generalRequest.resolve(page([chatMessage('g1')]))
      await selectingGeneral

      expect(store.currentChatChannel).toEqual(random)
      expect(conversationStore().currentMessages).toEqual([chatMessage('r1')])
    })
  })

  describe('servers', () => {
    it('requests a page of servers, appends them and returns the page', async () => {
      const serversPage = page([{ id: 's1' }, { id: 's2' }] as ChatServer[], 'cursor-2')
      serverService.getServers.mockResolvedValueOnce(serversPage)
      const store = serverInfoStore()

      expect(await store.getChatServers(null)).toEqual(serversPage)
      expect(serverService.getServers).toHaveBeenCalledWith(null)
      expect(store.servers).toEqual(serversPage.items)
    })

    it('appends the next page of servers', async () => {
      serverService.getServers
        .mockResolvedValueOnce(page([{ id: 's1' }] as ChatServer[], 'cursor-2'))
        .mockResolvedValueOnce(page([{ id: 's2' }] as ChatServer[]))
      const store = serverInfoStore()

      await store.getChatServers(null)
      await store.getChatServers('cursor-2')

      expect(serverService.getServers).toHaveBeenLastCalledWith('cursor-2')
      expect(store.servers.map((s) => s.id)).toEqual(['s1', 's2'])
    })

    it('returns the page without changing the servers when it has no items', async () => {
      const emptyPage = { next: null, total: 0, pageSize: 20 } as unknown as PageResult<ChatServer>
      serverService.getServers.mockResolvedValueOnce(emptyPage)
      const store = serverInfoStore()

      expect(await store.getChatServers(null)).toBe(emptyPage)
      expect(store.servers).toEqual([])
    })

    it('adds a server', () => {
      const store = serverInfoStore()

      store.addChatServer({ id: 's1' } as ChatServer)

      expect(store.servers).toEqual([{ id: 's1' }])
    })
  })

  describe('updateServerProfile', () => {
    const picture = { mediaFileId: 'f1', fileName: 'owl.png', url: 'https://media.test/owl.png' }

    it('shows the new name and picture in the open server and in the server list', async () => {
      const store = await storeWithServer()
      store.addChatServer({ id: 's1', name: 'My Server' } as ChatServer)
      store.addChatServer({ id: 's2', name: 'Other' } as ChatServer)

      store.updateServerProfile({
        id: 's1',
        name: 'Renamed',
        profilePicture: picture,
        channels: [],
        createdAt: '',
        modifiedAt: '2026-12-15T10:00:00Z',
      })

      expect(store.currentServer?.name).toBe('Renamed')
      expect(store.currentServer?.profilePicture).toEqual(picture)
      expect(store.currentServer?.modifiedAt).toBe('2026-12-15T10:00:00Z')
      expect(store.servers.map((s) => s.name)).toEqual(['Renamed', 'Other'])
      expect(store.servers[0]!.profilePicture).toEqual(picture)
      expect(store.servers[1]!.profilePicture).toBeUndefined()
    })

    it('keeps the channels of the open server (the response is not used for them)', async () => {
      const store = await storeWithServer([general, random], 'general')

      store.updateServerProfile({
        id: 's1',
        name: 'Renamed',
        channels: [],
      } as unknown as ChatServer)

      expect(store.currentServer?.channels).toEqual([general, random])
      expect(store.channels).toEqual([general, random])
      expect(store.currentChatChannel?.id).toBe('general')
    })

    it('does not touch the open server when another server changes', async () => {
      const store = await storeWithServer()
      store.addChatServer({ id: 's2', name: 'Other' } as ChatServer)

      store.updateServerProfile({ id: 's2', name: 'Other renamed' } as ChatServer)

      expect(store.currentServer?.name).toBe('My Server')
      expect(store.servers[0]!.name).toBe('Other renamed')
    })
  })

  describe('setCurrentServer', () => {
    it('loads the server and shows its channels with none open', async () => {
      serverService.getServerById.mockResolvedValueOnce({ id: 's1', channels: [general, random] })
      const store = serverInfoStore()

      await store.setCurrentServer('s1')

      expect(serverService.getServerById).toHaveBeenCalledWith('s1')
      expect(store.currentServer?.id).toBe('s1')
      expect(store.channels).toEqual([general, random])
      expect(store.currentChatChannel).toBeUndefined()
    })

    it('replaces the channels and leaves the conversation of the previous server', async () => {
      const store = await storeWithServer([general, random], 'general')
      const other = channel('other')
      serverService.getServerById.mockResolvedValueOnce({ id: 's2', channels: [other] })

      await store.setCurrentServer('s2')

      expect(store.channels).toEqual([other])
      expect(store.currentChatChannel).toBeUndefined()
      expect(conversationStore().currentConversationId).toBe('')
      expect(conversationStore().currentMessages).toEqual([])
      expect(ws.unsubscribe).toHaveBeenCalledWith('conversation-general')
    })

    it('does not touch the channels when the server is not found', async () => {
      serverService.getServerById.mockResolvedValueOnce(undefined)
      const store = serverInfoStore()
      store.setServerChannels([general])

      await store.setCurrentServer('missing')

      expect(store.currentServer).toBeUndefined()
      expect(store.channels).toEqual([general])
    })

    it('sets the server of the settings page without any request', async () => {
      const store = serverInfoStore()

      await store.setCurrentServerSettings({ id: 's1' } as ChatServer)

      expect(store.currentServer).toEqual({ id: 's1' })
      expect(serverService.getServerById).not.toHaveBeenCalled()
    })
  })

  describe('fetchServerChannels', () => {
    it('uses the channels of the current server without a request by default', async () => {
      const store = await storeWithServer([general])

      await store.fetchServerChannels(store.currentServer!)

      expect(channelService.getChannelsByServerId).not.toHaveBeenCalled()
      expect(store.channels).toEqual([general])
    })

    it('requests the channels of the server when makeRequest is true', async () => {
      channelService.getChannelsByServerId.mockResolvedValueOnce([general, random])
      const store = await storeWithServer([])

      await store.fetchServerChannels(store.currentServer!, true)

      expect(channelService.getChannelsByServerId).toHaveBeenCalledWith('s1')
      expect(store.currentServer?.channels).toEqual([general, random])
      expect(store.channels).toEqual([general, random])
    })

    it('shows no channels when the server has none', async () => {
      const store = serverInfoStore()
      store.setServerChannels([general])
      await store.setCurrentServerSettings({ id: 's1' } as ChatServer)

      await store.fetchServerChannels(store.currentServer!)

      expect(store.channels).toEqual([])
    })

    it('closes the open channel and leaves its conversation', async () => {
      const store = await storeWithServer([general, random], 'general')

      await store.fetchServerChannels(store.currentServer!)

      expect(store.currentChatChannel).toBeUndefined()
      expect(conversationStore().currentConversationId).toBe('')
      expect(conversationStore().currentMessages).toEqual([])
      expect(ws.unsubscribe).toHaveBeenCalledWith('conversation-general')
    })

    it('does not open a conversation that finishes loading after changing server', async () => {
      const request = deferred<PageResult<ChatMessage>>()
      messageService.getMessagesByConversationId.mockReturnValueOnce(request.promise)
      const store = await storeWithServer([general])

      const selecting = store.selectChannel('general')
      await store.fetchServerChannels(store.currentServer!)
      request.resolve(page([chatMessage('g1')]))
      await selecting

      expect(store.currentChatChannel).toBeUndefined()
      expect(conversationStore().currentMessages).toEqual([])
    })

    it('ignores a conversation that finishes loading while the channels are being requested', async () => {
      const messages = deferred<PageResult<ChatMessage>>()
      const channels = deferred<ChatChannel[]>()
      messageService.getMessagesByConversationId.mockReturnValueOnce(messages.promise)
      channelService.getChannelsByServerId.mockReturnValueOnce(channels.promise)
      const store = await storeWithServer([general])

      const selecting = store.selectChannel('general')
      const fetching = store.fetchServerChannels(store.currentServer!, true)
      messages.resolve(page([chatMessage('g1')])) // arrives before the channels
      await selecting

      expect(conversationStore().currentMessages).toEqual([])

      channels.resolve([general])
      await fetching
    })
  })

  describe('server permissions', () => {
    const A = { id: 'A', name: 'A', channels: [] } as unknown as ChatServer
    const B = { id: 'B', name: 'B', channels: [] } as unknown as ChatServer
    const ADMIN = [
      ServerPermissionType.SendMessages,
      ServerPermissionType.AddMembers,
      ServerPermissionType.CreateChannels,
    ]

    it('setCurrentServer loads the permissions of the user in that server', async () => {
      serverService.getServerById.mockResolvedValueOnce(A)
      permissionsService.getUserPermissions.mockResolvedValueOnce(ADMIN)
      const store = serverInfoStore()

      await store.setCurrentServer('A')

      expect(permissionsService.getUserPermissions).toHaveBeenCalledExactlyOnceWith('A')
      expect(store.serverPermissions).toEqual(ADMIN)
    })

    it('keeps an empty list for a member without permissions', async () => {
      serverService.getServerById.mockResolvedValueOnce(A)
      permissionsService.getUserPermissions.mockResolvedValueOnce([])
      const store = serverInfoStore()

      await store.setCurrentServer('A')

      expect(store.serverPermissions).toEqual([])
    })

    it('does not request permissions when the server is not found', async () => {
      serverService.getServerById.mockResolvedValueOnce(undefined)
      const store = serverInfoStore()

      await store.setCurrentServer('missing')

      expect(permissionsService.getUserPermissions).not.toHaveBeenCalled()
      expect(store.serverPermissions).toEqual([])
    })

    it('replaces the permissions of the previous server (admin in A, nothing in B)', async () => {
      serverService.getServerById.mockImplementation(async (id: string) => (id == 'A' ? A : B))
      permissionsService.getUserPermissions.mockImplementation(async (id: string) =>
        id == 'A' ? ADMIN : []
      )
      const store = serverInfoStore()

      await store.setCurrentServer('A')
      expect(store.serverPermissions).toEqual(ADMIN)

      await store.setCurrentServer('B')
      expect(store.serverPermissions).toEqual([])

      await store.setCurrentServer('A')
      expect(store.serverPermissions).toEqual(ADMIN)
    })

    it('drops the permissions of the previous server while the new server is loading', async () => {
      const store = serverInfoStore()
      await store.setCurrentServerSettings(A)
      store.serverPermissions = ADMIN
      const server = deferred<ChatServer>()
      serverService.getServerById.mockReturnValueOnce(server.promise)

      const loading = store.setCurrentServer('B')

      // B is not loaded yet, but the user is no longer in A
      expect(store.serverPermissions).toEqual([])
      server.resolve(B)
      await loading
    })

    it('keeps the permissions when the same server is loaded again', async () => {
      const store = serverInfoStore()
      await store.setCurrentServerSettings(A)
      store.serverPermissions = ADMIN
      const server = deferred<ChatServer>()
      serverService.getServerById.mockReturnValueOnce(server.promise)
      permissionsService.getUserPermissions.mockResolvedValueOnce(ADMIN)

      const loading = store.setCurrentServer('A')

      expect(store.serverPermissions).toEqual(ADMIN)
      server.resolve(A)
      await loading
      expect(store.serverPermissions).toEqual(ADMIN)
    })

    it('does not keep the permissions of the previous server when the new ones fail', async () => {
      const store = serverInfoStore()
      await store.setCurrentServerSettings(A)
      store.serverPermissions = ADMIN
      serverService.getServerById.mockResolvedValueOnce(B)
      permissionsService.getUserPermissions.mockRejectedValueOnce(new ApiError(400, 'No access'))

      await expect(store.setCurrentServer('B')).rejects.toThrow('No access')

      expect(store.serverPermissions).toEqual([])
    })

    it('ignores the permissions of a server the user already left', async () => {
      const store = serverInfoStore()
      await store.setCurrentServerSettings(A)
      const permissionsOfA = deferred<ServerPermissionType[]>()
      permissionsService.getUserPermissions.mockReturnValueOnce(permissionsOfA.promise)

      const loadingA = store.getCurrentServerPermissions()
      // The user opens B before the permissions of A arrive
      await store.setCurrentServerSettings(B)
      permissionsService.getUserPermissions.mockResolvedValueOnce([])
      await store.getCurrentServerPermissions()
      permissionsOfA.resolve(ADMIN)
      await loadingA

      expect(store.currentServer?.id).toBe('B')
      expect(store.serverPermissions).toEqual([])
    })

    it('setCurrentServerSettings drops the permissions when the server changes', async () => {
      const store = serverInfoStore()
      await store.setCurrentServerSettings(A)
      store.serverPermissions = ADMIN

      await store.setCurrentServerSettings(B)

      expect(store.serverPermissions).toEqual([])
      expect(permissionsService.getUserPermissions).not.toHaveBeenCalled()
    })

    it('setCurrentServerSettings keeps the permissions for the same server', async () => {
      const store = serverInfoStore()
      await store.setCurrentServerSettings(A)
      store.serverPermissions = ADMIN

      await store.setCurrentServerSettings({ ...A, name: 'Renamed' })

      expect(store.serverPermissions).toEqual(ADMIN)
    })

    it('setCurrentServerSettings(undefined) (direct conversations) drops the permissions', async () => {
      const store = serverInfoStore()
      await store.setCurrentServerSettings(A)
      store.serverPermissions = ADMIN

      await store.setCurrentServerSettings(undefined)

      expect(store.serverPermissions).toEqual([])
    })

    it('getCurrentServerPermissions returns nothing without a current server', async () => {
      const store = serverInfoStore()

      expect(await store.getCurrentServerPermissions()).toEqual([])
      expect(permissionsService.getUserPermissions).not.toHaveBeenCalled()
    })

    it('getCurrentServerPermissions loads and returns the permissions of the current server', async () => {
      const store = serverInfoStore()
      await store.setCurrentServerSettings(B)
      permissionsService.getUserPermissions.mockResolvedValueOnce([
        ServerPermissionType.ModifyRoles,
      ])

      const result = await store.getCurrentServerPermissions()

      expect(permissionsService.getUserPermissions).toHaveBeenCalledWith('B')
      expect(result).toEqual([ServerPermissionType.ModifyRoles])
      expect(store.serverPermissions).toEqual([ServerPermissionType.ModifyRoles])
    })
  })
})
