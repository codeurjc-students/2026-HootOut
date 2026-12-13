<script setup lang="ts">
  import CustomEmojiImage from './CustomEmojiImage.vue'
  import EmojiImage from './EmojiImage.vue'
  import type { EmojiItem } from '@/types'

  const { item, size = 22 } = defineProps<{ item: EmojiItem; size?: number }>()
</script>

<template>
  <CustomEmojiImage v-if="item.custom" :name="item.name" :url="item.custom.url" :size="size" />
  <EmojiImage v-else :emoji="item.emoji" :size="size" />
</template>
