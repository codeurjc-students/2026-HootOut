import { conversationStore } from '@/stores/conversation'
import { serverEmojisStore } from '@/stores/serverEmojis'
import { serverInfoStore } from '@/stores/serverInfo'
import type { ServerEmoji } from '@/types'
import { storeToRefs } from 'pinia'
import { computed, watch } from 'vue'

// Opening the picker asks for the emojis again when they are older than this, so that the ones
// that another member added in the meantime show up, without a request on every open
export const PICKER_REFRESH_MS = 15 * 1000

/**
 * The custom emojis that can be used in the open conversation: the ones of its server when it is
 * a channel, none in a direct conversation. They are loaded when the server changes
 */
export function useConversationEmojis() {
  const { currentServer, currentChatChannel } = storeToRefs(serverInfoStore())
  const { currentConversationId } = storeToRefs(conversationStore())
  const emojisStore = serverEmojisStore()

  const serverId = computed(() => {
    const channel = currentChatChannel.value
    const isChannel =
      !!channel &&
      !!currentConversationId.value &&
      channel.chatConversationId === currentConversationId.value
    return isChannel ? currentServer.value?.id : undefined
  })

  const emojis = computed<ServerEmoji[]>(() =>
    serverId.value ? emojisStore.getEmojis(serverId.value) : []
  )

  const serverName = computed(() => (serverId.value ? currentServer.value?.name : undefined))

  watch(
    serverId,
    (id) => {
      // Without the emojis, ":name:" is sent as text: nothing else breaks
      if (id) emojisStore.loadEmojis(id).catch(() => {})
    },
    { immediate: true }
  )

  /** Loads them again (when the picker opens) if they were loaded more than PICKER_REFRESH_MS ago */
  function refresh() {
    const id = serverId.value
    if (!id) return
    const loadedAt = emojisStore.byServer[id]?.loadedAt ?? 0
    emojisStore.loadEmojis(id, Date.now() - loadedAt > PICKER_REFRESH_MS).catch(() => {})
  }

  return { emojis, serverName, refresh }
}
