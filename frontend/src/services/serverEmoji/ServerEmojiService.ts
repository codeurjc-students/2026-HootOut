import type { CreateServerEmojiRequest, ServerEmoji, UpdateServerEmojiRequest } from '@/types'
import { deleteHTTP, get, post, put } from '../common/api/ApiService'

const ServerEmojiService = {
  getServerEmojis: async function (serverId: string): Promise<ServerEmoji[]> {
    return await get(`serverEmoji/${serverId}/emojis`)
  },

  createServerEmoji: async function (
    request: CreateServerEmojiRequest,
    serverId: string
  ): Promise<ServerEmoji> {
    return await post(`serverEmoji/${serverId}/emoji`, request)
  },

  updateServerEmoji: async function (
    request: UpdateServerEmojiRequest,
    serverId: string,
    emojiId: string
  ): Promise<ServerEmoji> {
    return await put(`serverEmoji/${serverId}/emoji/${emojiId}`, request)
  },

  deleteServerEmoji: async function (serverId: string, emojiId: string): Promise<void> {
    return await deleteHTTP(`serverEmoji/${serverId}/emoji/${emojiId}`)
  },
}

export default ServerEmojiService
