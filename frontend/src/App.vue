<script setup lang="ts">
  import { RouterView, useRoute } from 'vue-router'
  import MainLayout from '@/components/layouts/MainLayout.vue'
  import NoLayout from '@/components/layouts/NoLayout.vue'
  import HomeLayout from '@/components/layouts/HomeLayout.vue'
  import { computed } from 'vue'
  import { useSingleMedia } from '@/composables/useSingleMedia.ts'
  import { Toaster } from 'vue-sonner'

  const layouts = {
    MainLayout,
    NoLayout,
    HomeLayout,
  }

  const route = useRoute()

  const currentLayout = computed(() => {
    const layoutName = (route.meta.layout || 'NoLayout') as keyof typeof layouts
    return layouts[layoutName]
  })

  useSingleMedia()
</script>

<template>
  <component :is="currentLayout">
    <RouterView v-slot="{ Component }">
      <component :is="Component" :key="$route.fullPath" />
    </RouterView>
  </component>

  <!-- Toasts of the whole app. Shown with notify (services/notifications/NotificationService) -->
  <Toaster
    class="hootout-toaster"
    theme="dark"
    position="top-right"
    :offset="{ top: 'calc(var(--navbar-height) + 0.75rem)', right: '1rem' }"
    :mobile-offset="{ top: 'calc(var(--navbar-height) + 0.5rem)' }"
    :duration="4000"
    :visible-toasts="4"
    rich-colors
    close-button
    closeButtonPosition="top-right"
    container-aria-label="Notifications"
  />
</template>
