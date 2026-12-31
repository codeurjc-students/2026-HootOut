<script setup lang="ts">
  import { ServerPermissionType } from '@/types/permissions.ts'
  import ChatInfo from './chatConversation/ChatInfo.vue'
  import ChatMessageBar from './chatConversation/ChatMessageBar.vue'
  import ChatMessages from './chatConversation/ChatMessages.vue'
  import type { RouteLocationRaw } from 'vue-router'
  import { usePermissions } from '@/composables/usePermissions.ts'

  const { backLink, chatName } = defineProps<{
    backLink: RouteLocationRaw
    chatName: string | undefined
    isDirectConversation: boolean
  }>()

  const { hasPermissions } = usePermissions()
</script>

<template>
  <div
    v-if="chatName"
    id="chat"
    class="chat-conversation grid min-w-0 grid-rows-[auto_1fr_auto] border-1 background-primary"
  >
    <ChatInfo :chat-name="chatName" :back-link="backLink"> <slot></slot></ChatInfo>
    <ChatMessages />
    <ChatMessageBar
      v-if="isDirectConversation || hasPermissions(ServerPermissionType.SendMessages)"
      :chat-name="chatName"
    />
  </div>
  <div v-else class="chat-conversation border-1 background-primary p-4">Start a new chat</div>
</template>

<style>
  .chat-conversation {
    max-height: calc(var(--app-height) - var(--navbar-height));
    grid-template-columns: minmax(0, 1fr);
  }
</style>
