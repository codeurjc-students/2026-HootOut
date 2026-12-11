<script setup lang="ts">
  import CustomEmojiImage from '@/components/shared/emoji/CustomEmojiImage.vue'
  import EmojiImage from '@/components/shared/emoji/EmojiImage.vue'
  import { splitMessage } from '@/services/emoji/messageSegments'
  import type { CustomEmoji } from '@/types'
  import { computed } from 'vue'

  const { content, customEmojis = [] } = defineProps<{
    content: string | null | undefined
    /** The custom emojis that can be drawn. A token without its emoji here is shown as text */
    customEmojis?: CustomEmoji[]
  }>()

  // Text stays text (no v-html): only the emojis become images
  const segments = computed(() => splitMessage(content ?? ''))
  const emojisById = computed(() => new Map(customEmojis.map((x) => [x.id.toLowerCase(), x])))
</script>

<template>
  <span class="message-content">
    <template v-for="(segment, index) in segments" :key="index">
      <EmojiImage v-if="segment.type === 'emoji'" :emoji="segment.emoji" />
      <CustomEmojiImage
        v-else-if="segment.type === 'custom'"
        :name="emojisById.get(segment.id)?.name ?? segment.name"
        :url="emojisById.get(segment.id)?.url"
      />
      <template v-else>{{ segment.text }}</template>
    </template>
  </span>
</template>
