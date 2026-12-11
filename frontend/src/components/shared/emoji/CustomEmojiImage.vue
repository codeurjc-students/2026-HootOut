<script setup lang="ts">
  import { ref, watch } from 'vue'

  const {
    name,
    url,
    size = 22,
  } = defineProps<{
    name: string
    /** Signed URL of the image. Without it (deleted emoji) the name is shown as text */
    url?: string | null
    /** Width and height in px */
    size?: number
  }>()

  const failed = ref(false)
  watch(
    () => url,
    () => (failed.value = false)
  )
</script>

<template>
  <span v-if="!url || failed" class="emoji-text custom-emoji-text">:{{ name }}:</span>
  <!-- alt is ":name:": screen readers read it and copying the text keeps it -->
  <img
    v-else
    class="custom-emoji inline-block object-contain align-[-0.25em]"
    :src="url"
    :alt="`:${name}:`"
    :title="`:${name}:`"
    :width="size"
    :height="size"
    draggable="false"
    loading="lazy"
    decoding="async"
    @error="failed = true"
  />
</template>
