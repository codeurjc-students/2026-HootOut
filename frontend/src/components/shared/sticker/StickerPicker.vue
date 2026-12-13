<script setup lang="ts">
  import type { ServerSticker } from '@/types'
  import { onMounted, ref } from 'vue'

  // Size of a sticker in the grid
  const STICKER_PICKER_SIZE = 96

  const {
    stickers,
    serverName = 'Server',
    loading = false,
  } = defineProps<{
    stickers: ServerSticker[]
    serverName?: string
    loading?: boolean
  }>()

  const emit = defineEmits<{
    select: [sticker: ServerSticker]
    close: []
  }>()

  const dialog = ref<HTMLElement>()

  onMounted(() => dialog.value?.focus())
</script>

<template>
  <div
    ref="dialog"
    id="sticker-picker"
    role="dialog"
    aria-label="Sticker picker"
    tabindex="-1"
    class="flex h-96 w-[22rem] flex-col rounded-[10px] border-1 background-primary shadow-lg outline-none"
    @keydown.esc.stop="emit('close')"
  >
    <div class="px-3 py-2 text-sm font-semibold border-bottom-1">{{ serverName }} stickers</div>
    <div v-if="loading && stickers.length === 0" class="p-4 text-sm">Loading stickers...</div>
    <div v-else-if="stickers.length === 0" id="no-stickers-to-send" class="p-4 text-sm">
      This server has no stickers yet.
    </div>
    <div v-else class="grow overflow-y-auto p-2">
      <div class="grid grid-cols-3 gap-1">
        <button
          v-for="sticker in stickers"
          :key="sticker.id"
          type="button"
          class="sticker-option pointer flex items-center justify-center rounded-sm p-1 hover:background-light"
          :aria-label="`Send ${sticker.name}`"
          :title="sticker.name"
          @click="emit('select', sticker)"
        >
          <img
            class="object-contain"
            :src="sticker.url"
            :alt="sticker.name"
            :width="STICKER_PICKER_SIZE"
            :height="STICKER_PICKER_SIZE"
            :style="{ width: `${STICKER_PICKER_SIZE}px`, height: `${STICKER_PICKER_SIZE}px` }"
            draggable="false"
            loading="lazy"
          />
        </button>
      </div>
    </div>
  </div>
</template>
