import type { CreateServerEmojiRequest, ServerEmoji, UpdateServerEmojiRequest } from '@/types'
import { deleteHTTP, get, post, put } from '../common/api/ApiService'

const ServerEmojiService = {
  getServerEmojis: async function (serverId: string): Promise<ServerEmoji[]> {
    return await get(`chatServers/${serverId}/emojis`)
  },

  createServerEmoji: async function (
    request: CreateServerEmojiRequest,
    serverId: string
  ): Promise<ServerEmoji> {
    return await post(`chatServers/${serverId}/emojis`, request)
  },

  updateServerEmoji: async function (
    request: UpdateServerEmojiRequest,
    serverId: string,
    emojiId: string
  ): Promise<ServerEmoji> {
    return await put(`chatServers/${serverId}/emojis/${emojiId}`, request)
  },

  deleteServerEmoji: async function (serverId: string, emojiId: string): Promise<void> {
    return await deleteHTTP(`chatServers/${serverId}/emojis/${emojiId}`)
  },
}

export default ServerEmojiService
