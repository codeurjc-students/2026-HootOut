import { defineStore } from 'pinia'
import { ref } from 'vue'
import ServerEmojiService from '@/services/serverEmoji/ServerEmojiService'
import type { ServerEmoji } from '@/types'

// The image URLs are signed for 1 hour: the emojis are requested again a while before that
export const SERVER_EMOJIS_MAX_AGE_MS = 45 * 60 * 1000

interface CachedEmojis {
  emojis: ServerEmoji[]
  loadedAt: number
}

/**
 * Custom emojis of each server, oldest first (the order of the API).
 * The settings page changes them through this store, so the picker (phase 2b) sees the
 * changes without asking the API again.
 */
export const serverEmojisStore = defineStore('serverEmojis', () => {
  const byServer = ref<Record<string, CachedEmojis>>({})
  const pending = new Map<string, Promise<ServerEmoji[]>>()

  function getEmojis(serverId: string): ServerEmoji[] {
    return byServer.value[serverId]?.emojis ?? []
  }

  function isFresh(serverId: string): boolean {
    const cached = byServer.value[serverId]
    return !!cached && Date.now() - cached.loadedAt < SERVER_EMOJIS_MAX_AGE_MS
  }

  /** Loads the emojis of the server, unless they were loaded recently. A request in flight is reused */
  async function loadEmojis(serverId: string, force = false): Promise<ServerEmoji[]> {
    if (!force && isFresh(serverId)) return getEmojis(serverId)

    const inFlight = pending.get(serverId)
    if (inFlight) return inFlight

    const request = ServerEmojiService.getServerEmojis(serverId)
      .then((emojis) => {
        byServer.value[serverId] = { emojis, loadedAt: Date.now() }
        return byServer.value[serverId].emojis
      })
      .finally(() => pending.delete(serverId))
    pending.set(serverId, request)
    return request
  }

  async function createEmoji(serverId: string, name: string, mediaFileId: string) {
    const emoji = await ServerEmojiService.createServerEmoji({ name, mediaFileId }, serverId)
    const cached = byServer.value[serverId]
    if (cached) {
      cached.emojis.push(emoji)
    } else {
      byServer.value[serverId] = { emojis: [emoji], loadedAt: Date.now() }
    }
    return emoji
  }

  async function renameEmoji(serverId: string, emojiId: string, name: string) {
    const updated = await ServerEmojiService.updateServerEmoji({ name }, serverId, emojiId)
    const emojis = byServer.value[serverId]?.emojis
    const index = emojis?.findIndex((x) => x.id === emojiId) ?? -1
    if (emojis && index >= 0) emojis[index] = updated
    return updated
  }

  async function deleteEmoji(serverId: string, emojiId: string) {
    await ServerEmojiService.deleteServerEmoji(serverId, emojiId)
    const cached = byServer.value[serverId]
    if (cached) cached.emojis = cached.emojis.filter((x) => x.id !== emojiId)
  }

  function clear() {
    byServer.value = {}
    pending.clear()
  }

  return { byServer, getEmojis, loadEmojis, createEmoji, renameEmoji, deleteEmoji, clear }
})
