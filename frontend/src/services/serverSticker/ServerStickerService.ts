import type { CreateServerStickerRequest, ServerSticker, UpdateServerStickerRequest } from '@/types'
import { deleteHTTP, get, post, put } from '../common/api/ApiService'

const ServerStickerService = {
  getServerStickers: async function (serverId: string): Promise<ServerSticker[]> {
    return await get(`chatServers/${serverId}/stickers`)
  },

  createServerSticker: async function (
    request: CreateServerStickerRequest,
    serverId: string
  ): Promise<ServerSticker> {
    return await post(`chatServers/${serverId}/stickers`, request)
  },

  updateServerSticker: async function (
    request: UpdateServerStickerRequest,
    serverId: string,
    stickerId: string
  ): Promise<ServerSticker> {
    return await put(`chatServers/${serverId}/stickers/${stickerId}`, request)
  },

  deleteServerSticker: async function (serverId: string, stickerId: string): Promise<void> {
    return await deleteHTTP(`chatServers/${serverId}/stickers/${stickerId}`)
  },
}

export default ServerStickerService
