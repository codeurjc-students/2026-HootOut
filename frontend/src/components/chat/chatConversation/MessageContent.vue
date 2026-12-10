<script setup lang="ts">
  import EmojiImage from '@/components/shared/emoji/EmojiImage.vue'
  import { splitMessage } from '@/services/emoji/messageSegments'
  import { computed } from 'vue'

  const { content } = defineProps<{ content: string | null | undefined }>()

  // Text stays text (no v-html): only the emojis become images
  const segments = computed(() => splitMessage(content ?? ''))
</script>

<template>
  <span class="message-content">
    <template v-for="(segment, index) in segments" :key="index">
      <EmojiImage v-if="segment.type === 'emoji'" :emoji="segment.emoji" />
      <template v-else>{{ segment.text }}</template>
    </template>
  </span>
</template>
