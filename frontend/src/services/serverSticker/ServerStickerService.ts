import type { CreateServerStickerRequest, ServerSticker, UpdateServerStickerRequest } from '@/types'
import { deleteHTTP, get, post, put } from '../common/api/ApiService'

const ServerStickerService = {
  getServerStickers: async function (serverId: string): Promise<ServerSticker[]> {
    return await get(`serverSticker/${serverId}/stickers`)
  },

  createServerSticker: async function (
    request: CreateServerStickerRequest,
    serverId: string
  ): Promise<ServerSticker> {
    return await post(`serverSticker/${serverId}/sticker`, request)
  },

  updateServerSticker: async function (
    request: UpdateServerStickerRequest,
    serverId: string,
    stickerId: string
  ): Promise<ServerSticker> {
    return await put(`serverSticker/${serverId}/sticker/${stickerId}`, request)
  },

  deleteServerSticker: async function (serverId: string, stickerId: string): Promise<void> {
    return await deleteHTTP(`serverSticker/${serverId}/sticker/${stickerId}`)
  },
}

export default ServerStickerService
