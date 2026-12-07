<script setup lang="ts">
  import { serverInfoStore } from '@/stores/serverInfo'
  import type { ServerPermissionType } from '@/types'
  import { storeToRefs } from 'pinia'
  import { computed } from 'vue'

  const { permissions } = defineProps<{
    permissions: ServerPermissionType[]
  }>()

  const { serverPermissions } = storeToRefs(serverInfoStore())

  const show = computed(() => permissions.some((x) => serverPermissions.value.includes(x)))
</script>

<template>
  <slot v-if="show"></slot>
</template>
