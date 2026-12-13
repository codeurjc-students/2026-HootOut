<script setup lang="ts">
  import type { MessageSticker } from '@/types'
  import { ref, watch } from 'vue'

  // Largest side of a sticker in the chat
  const STICKER_SIZE = 160

  const { sticker } = defineProps<{
    /** The sticker of the message. Null when it was deleted */
    sticker?: MessageSticker | null
  }>()

  const failed = ref(false)
  watch(
    () => sticker?.url,
    () => (failed.value = false)
  )
</script>

<template>
  <div
    v-if="!sticker"
    class="message-sticker-deleted my-1 inline-flex items-center gap-2 rounded-sm border-1 px-3 py-2 text-sm opacity-75"
  >
    <span class="material-symbols-sharp text-base!" aria-hidden="true">hide_image</span>
    Deleted sticker
  </div>
  <!-- The image could not be loaded: the name is shown instead -->
  <div
    v-else-if="failed"
    class="message-sticker-text my-1 inline-flex rounded-sm border-1 px-3 py-2 text-sm"
  >
    {{ sticker.name }}
  </div>
  <img
    v-else
    class="message-sticker my-1 block object-contain"
    :src="sticker.url"
    :alt="sticker.name"
    :title="sticker.name"
    :width="STICKER_SIZE"
    :height="STICKER_SIZE"
    :style="{ maxWidth: `${STICKER_SIZE}px`, maxHeight: `${STICKER_SIZE}px` }"
    draggable="false"
    loading="lazy"
    @error="failed = true"
  />
</template>
