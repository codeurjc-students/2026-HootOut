import { conversationStore } from '@/stores/conversation'
import { serverInfoStore } from '@/stores/serverInfo'
import { serverStickersStore } from '@/stores/serverStickers'
import type { ServerSticker } from '@/types'
import { storeToRefs } from 'pinia'
import { computed, watch } from 'vue'
import { PICKER_REFRESH_MS } from './useConversationEmojis'

/**
 * The stickers that can be sent in the open conversation: the ones of its server when it is a
 * channel. In a direct conversation there are none and canUse is false. They are loaded when the
 * server changes
 */
export function useConversationStickers() {
  const { currentServer, currentChatChannel } = storeToRefs(serverInfoStore())
  const { currentConversationId } = storeToRefs(conversationStore())
  const stickersStore = serverStickersStore()

  const serverId = computed(() => {
    const channel = currentChatChannel.value
    const isChannel =
      !!channel &&
      !!currentConversationId.value &&
      channel.chatConversationId === currentConversationId.value
    return isChannel ? currentServer.value?.id : undefined
  })

  const canUse = computed(() => !!serverId.value)

  const stickers = computed<ServerSticker[]>(() =>
    serverId.value ? stickersStore.getStickers(serverId.value) : []
  )

  const serverName = computed(() => (serverId.value ? currentServer.value?.name : undefined))

  const loading = computed(() => !!serverId.value && !stickersStore.byServer[serverId.value])

  watch(
    serverId,
    (id) => {
      if (id) stickersStore.loadStickers(id).catch(() => {})
    },
    { immediate: true }
  )

  /** Loads them again (when the picker opens) if they were loaded more than PICKER_REFRESH_MS ago */
  function refresh() {
    const id = serverId.value
    if (!id) return
    const loadedAt = stickersStore.byServer[id]?.loadedAt ?? 0
    stickersStore.loadStickers(id, Date.now() - loadedAt > PICKER_REFRESH_MS).catch(() => {})
  }

  return { stickers, serverName, canUse, loading, refresh }
}
