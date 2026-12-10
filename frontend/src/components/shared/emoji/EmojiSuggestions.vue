<script setup lang="ts">
  import EmojiImage from '@/components/shared/emoji/EmojiImage.vue'
  import type { EmojiItem } from '@/types'

  const { suggestions, activeIndex } = defineProps<{
    suggestions: EmojiItem[]
    activeIndex: number
  }>()

  const emit = defineEmits<{
    select: [emoji: EmojiItem]
  }>()
</script>

<template>
  <ul
    id="emoji-suggestions"
    role="listbox"
    aria-label="Emoji suggestions"
    class="w-72 overflow-hidden rounded-[10px] border-1 background-primary py-1 shadow-lg"
  >
    <li
      v-for="(item, index) in suggestions"
      :key="item.emoji"
      role="option"
      class="emoji-suggestion pointer flex items-center gap-2 px-3 py-1"
      :class="{ 'background-light': index === activeIndex }"
      :aria-selected="index === activeIndex"
      @mousedown.prevent="emit('select', item)"
    >
      <EmojiImage :emoji="item.emoji" :size="22" />
      <span class="truncate text-sm">:{{ item.shortcode }}:</span>
    </li>
  </ul>
</template>
