import { defineStore } from 'pinia'
import { ref } from 'vue'
import ServerStickerService from '@/services/serverSticker/ServerStickerService'
import type { ServerSticker } from '@/types'

// The image URLs are signed for 1 hour: the stickers are requested again a while before that
export const SERVER_STICKERS_MAX_AGE_MS = 45 * 60 * 1000

interface CachedStickers {
  stickers: ServerSticker[]
  loadedAt: number
}

/**
 * Custom stickers of each server, oldest first (the order of the API).
 * The settings page changes them through this store, so the picker (phase 2b) sees the
 * changes without asking the API again.
 */
export const serverStickersStore = defineStore('serverStickers', () => {
  const byServer = ref<Record<string, CachedStickers>>({})
  const pending = new Map<string, Promise<ServerSticker[]>>()

  function getStickers(serverId: string): ServerSticker[] {
    return byServer.value[serverId]?.stickers ?? []
  }

  function isFresh(serverId: string): boolean {
    const cached = byServer.value[serverId]
    return !!cached && Date.now() - cached.loadedAt < SERVER_STICKERS_MAX_AGE_MS
  }

  /** Loads the stickers of the server, unless they were loaded recently. A request in flight is reused */
  async function loadStickers(serverId: string, force = false): Promise<ServerSticker[]> {
    if (!force && isFresh(serverId)) return getStickers(serverId)

    const inFlight = pending.get(serverId)
    if (inFlight) return inFlight

    const request = ServerStickerService.getServerStickers(serverId)
      .then((stickers) => {
        byServer.value[serverId] = { stickers, loadedAt: Date.now() }
        return byServer.value[serverId].stickers
      })
      .finally(() => pending.delete(serverId))
    pending.set(serverId, request)
    return request
  }

  async function createSticker(serverId: string, name: string, mediaFileId: string) {
    const sticker = await ServerStickerService.createServerSticker({ name, mediaFileId }, serverId)
    const cached = byServer.value[serverId]
    if (cached) {
      cached.stickers.push(sticker)
    } else {
      byServer.value[serverId] = { stickers: [sticker], loadedAt: Date.now() }
    }
    return sticker
  }

  async function renameSticker(serverId: string, stickerId: string, name: string) {
    const updated = await ServerStickerService.updateServerSticker({ name }, serverId, stickerId)
    const stickers = byServer.value[serverId]?.stickers
    const index = stickers?.findIndex((x) => x.id === stickerId) ?? -1
    if (stickers && index >= 0) stickers[index] = updated
    return updated
  }

  async function deleteSticker(serverId: string, stickerId: string) {
    await ServerStickerService.deleteServerSticker(serverId, stickerId)
    const cached = byServer.value[serverId]
    if (cached) cached.stickers = cached.stickers.filter((x) => x.id !== stickerId)
  }

  function clear() {
    byServer.value = {}
    pending.clear()
  }

  return { byServer, getStickers, loadStickers, createSticker, renameSticker, deleteSticker, clear }
})
