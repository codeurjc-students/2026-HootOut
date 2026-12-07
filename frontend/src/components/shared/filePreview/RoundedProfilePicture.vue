<script setup lang="ts">
  const { imgUrl, alt } = defineProps<{ imgUrl?: string | undefined; alt: string }>()
</script>

<template>
  <div>
    <img
      class="h-full w-full rounded-full border-1 object-cover"
      v-if="imgUrl"
      :src="imgUrl"
      alt="profile-picture"
    />
    <div v-else class="flex h-full justify-center self-center rounded-full border-1">
      <span class="server-btn-text inline-block self-center text-center">
        {{ alt }}
      </span>
    </div>
  </div>
</template>
