<script setup lang="ts">
  import ChatLayout from '@/components/chat/ChatLayout.vue'
  import wsMessageService from '@/services/common/websocketsMessage/WebSocketsMessageService'
  import { onUnmounted } from 'vue'

  onUnmounted(async () => {
    try {
      await wsMessageService.tryReconnect()
    } catch {
      // The members are shown offline; the automatic reconnection keeps trying
    }
  })
</script>

<template>
  <ChatLayout />
</template>
