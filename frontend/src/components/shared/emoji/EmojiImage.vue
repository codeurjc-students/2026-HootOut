<script setup lang="ts">
  import { emojiImageUrl } from '@/services/emoji/EmojiAssets'
  import { ref, watch } from 'vue'

  const { emoji, size = 22 } = defineProps<{
    /** The Unicode emoji */
    emoji: string
    /** Width and height in px */
    size?: number
  }>()

  // An emoji without image (newer than the image set) is shown as text
  const failed = ref(false)
  watch(
    () => emoji,
    () => (failed.value = false)
  )
</script>

<template>
  <span
    v-if="failed"
    class="emoji-text inline-block text-center"
    :style="{
      width: `${size}px`,
      fontSize: `${Math.round(size * 0.85)}px`,
      lineHeight: `${size}px`,
    }"
    >{{ emoji }}</span
  >
  <!-- alt is the emoji itself: screen readers read it and copying the text keeps it -->
  <img
    v-else
    class="emoji-image inline-block align-[-0.25em]"
    :src="emojiImageUrl(emoji)"
    :alt="emoji"
    :width="size"
    :height="size"
    draggable="false"
    loading="lazy"
    decoding="async"
    @error="failed = true"
  />
</template>
