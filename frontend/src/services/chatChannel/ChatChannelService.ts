import type { ChatChannel, CreateChatChannelRequest, UpdateChatChannelRequest } from '@/types'
import { deleteHTTP, get, post, put } from '../common/api/ApiService'

const channelsUrl = 'chatchannels'
const serverChannelsUrl = (serverId: string) => `chatServers/${serverId}/channels`

const ChatChannelService = {
  getChannelsByServerId: async function (serverId: string): Promise<Array<ChatChannel>> {
    return await get(serverChannelsUrl(serverId))
  },

  createNewChannel: async function (
    request: CreateChatChannelRequest,
    serverId: string
  ): Promise<ChatChannel> {
    return await post(serverChannelsUrl(serverId), request)
  },

  updateChatChannel: async function (
    request: UpdateChatChannelRequest,
    channelId: string
  ): Promise<ChatChannel> {
    return await put(`${channelsUrl}/${channelId}`, request)
  },

  deleteChatChannel: async function (id: string): Promise<string> {
    return await deleteHTTP(`${channelsUrl}/${id}`)
  },
}

export default ChatChannelService
