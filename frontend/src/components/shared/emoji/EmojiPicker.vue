<script setup lang="ts">
  import AnyEmojiImage from '@/components/shared/emoji/AnyEmojiImage.vue'
  import EmojiImage from '@/components/shared/emoji/EmojiImage.vue'
  import CustomEmojiImage from '@/components/shared/emoji/CustomEmojiImage.vue'
  import { searchCustomEmojis, toEmojiItem } from '@/services/emoji/customEmojis'
  import EmojiService, { searchEmojis } from '@/services/emoji/EmojiService'
  import { addRecentEmoji, getRecentEmojis } from '@/services/emoji/recentEmojis'
  import type { CustomEmoji, EmojiGroup, EmojiItem } from '@/types'
  import { computed, onMounted, ref, watch } from 'vue'

  const RECENT_TAB = 'recent'
  const SERVER_TAB = 'server'

  const { customEmojis = [], serverName = 'Server' } = defineProps<{
    /** Custom emojis of the server of the conversation. Empty in a direct conversation */
    customEmojis?: CustomEmoji[]
    serverName?: string
  }>()

  const emit = defineEmits<{
    select: [emoji: EmojiItem]
    close: []
  }>()

  const groups = ref<EmojiGroup[]>([])
  const loading = ref(true)
  const loadError = ref(false)
  const search = ref('')
  const recent = ref<string[]>(getRecentEmojis())
  const selectedTab = ref<string>(RECENT_TAB)
  const searchInput = ref<HTMLInputElement>()
  const scroller = ref<HTMLElement>()

  // Recent emojis are saved as text, the items come from the loaded groups
  const itemsByEmoji = computed(() => {
    const map = new Map<string, EmojiItem>()
    for (const group of groups.value) for (const item of group.emojis) map.set(item.emoji, item)
    return map
  })

  const recentItems = computed(() =>
    recent.value.map((x) => itemsByEmoji.value.get(x)).filter((x): x is EmojiItem => !!x)
  )

  const customItems = computed(() => customEmojis.map(toEmojiItem))

  const searching = computed(() => search.value.trim() !== '')

  const visibleEmojis = computed<EmojiItem[]>(() => {
    if (searching.value)
      return [
        ...searchCustomEmojis(customEmojis, search.value).map(toEmojiItem),
        ...searchEmojis(groups.value, search.value),
      ]
    if (selectedTab.value === RECENT_TAB) return recentItems.value
    if (selectedTab.value === SERVER_TAB) return customItems.value
    return groups.value.find((x) => x.id === selectedTab.value)?.emojis ?? []
  })

  const visibleTitle = computed(() => {
    if (searching.value) return 'Search results'
    if (selectedTab.value === RECENT_TAB) return 'Recently used'
    if (selectedTab.value === SERVER_TAB) return serverName
    return groups.value.find((x) => x.id === selectedTab.value)?.name ?? ''
  })

  // Another group or search starts at the top of the list
  watch([selectedTab, search], () => {
    if (scroller.value) scroller.value.scrollTop = 0
  })

  async function load() {
    loading.value = true
    loadError.value = false
    try {
      groups.value = await EmojiService.getEmojiGroups()
      // With nothing used yet, the emojis of the server or the first group are shown
      if (recentItems.value.length === 0)
        selectedTab.value =
          customItems.value.length > 0 ? SERVER_TAB : (groups.value[0]?.id ?? RECENT_TAB)
    } catch {
      loadError.value = true
    } finally {
      loading.value = false
    }
  }

  function selectTab(id: string) {
    selectedTab.value = id
    search.value = ''
  }

  // The server tab disappears if its emojis go (e.g. the last one is deleted)
  watch(customItems, (items) => {
    if (items.length === 0 && selectedTab.value === SERVER_TAB)
      selectedTab.value =
        recentItems.value.length > 0 ? RECENT_TAB : (groups.value[0]?.id ?? RECENT_TAB)
  })

  function pick(item: EmojiItem) {
    // Recent emojis are Unicode only: a custom one belongs to a single server
    if (!item.custom) recent.value = addRecentEmoji(item.emoji)
    emit('select', item)
  }

  onMounted(async () => {
    searchInput.value?.focus()
    await load()
  })
</script>

<template>
  <div
    id="emoji-picker"
    role="dialog"
    aria-label="Emoji picker"
    class="flex h-80 w-80 flex-col rounded-[10px] border-1 background-primary shadow-lg"
    @keydown.esc.stop="emit('close')"
  >
    <div class="p-2 border-bottom-1">
      <input
        ref="searchInput"
        v-model="search"
        id="emoji-search"
        type="text"
        aria-label="Search emojis"
        placeholder="Search emojis"
        autocomplete="off"
        class="w-full rounded-sm border-1 background-soft px-2 py-1"
      />
    </div>

    <div v-if="loading" class="p-4 text-sm">Loading emojis...</div>
    <div v-else-if="loadError" class="flex flex-col items-start gap-2 p-4 text-sm">
      <span>The emojis could not be loaded.</span>
      <button type="button" class="pointer rounded-sm border-1 px-2 py-1" @click="load">
        Try again
      </button>
    </div>

    <template v-else>
      <div role="tablist" aria-label="Emoji categories" class="flex px-1 border-bottom-1">
        <button
          v-if="recentItems.length > 0"
          type="button"
          role="tab"
          class="emoji-tab material-symbols-sharp pointer"
          :class="{ 'background-light': !searching && selectedTab === 'recent' }"
          :aria-selected="!searching && selectedTab === 'recent'"
          aria-label="Recently used"
          title="Recently used"
          @click="selectTab('recent')"
        >
          schedule
        </button>
        <button
          v-if="customItems.length > 0"
          type="button"
          role="tab"
          class="emoji-tab server-emoji-tab pointer"
          :class="{ 'background-light': !searching && selectedTab === SERVER_TAB }"
          :aria-selected="!searching && selectedTab === SERVER_TAB"
          :aria-label="serverName"
          :title="serverName"
          @click="selectTab(SERVER_TAB)"
        >
          <CustomEmojiImage
            :name="customItems[0]!.name"
            :url="customItems[0]!.custom!.url"
            :size="20"
          />
        </button>
        <button
          v-for="group in groups"
          :key="group.id"
          type="button"
          role="tab"
          class="emoji-tab pointer"
          :class="{ 'background-light': !searching && selectedTab === group.id }"
          :aria-selected="!searching && selectedTab === group.id"
          :aria-label="group.name"
          :title="group.name"
          @click="selectTab(group.id)"
        >
          <EmojiImage :emoji="group.icon" :size="20" />
        </button>
      </div>

      <div class="px-2 pt-1 text-xs font-semibold">{{ visibleTitle }}</div>
      <div ref="scroller" class="emoji-scroller grow overflow-y-auto px-1 pb-1">
        <div v-if="visibleEmojis.length === 0" class="p-2 text-sm">No emojis found</div>
        <div v-else class="grid grid-cols-8">
          <button
            v-for="item in visibleEmojis"
            :key="item.custom?.id ?? item.emoji"
            type="button"
            class="emoji-option pointer rounded-sm hover:background-light"
            :class="{ 'custom-emoji-option': !!item.custom }"
            :aria-label="item.name"
            :title="`:${item.shortcode}:`"
            @click="pick(item)"
          >
            <AnyEmojiImage :item="item" :size="26" />
          </button>
        </div>
      </div>
    </template>
  </div>
</template>

<style scoped>
  .emoji-tab {
    display: flex;
    flex: 1;
    align-items: center;
    justify-content: center;
    padding: 4px 0;
    font-size: 18px;
    border-radius: 4px;
  }

  .emoji-option {
    display: flex;
    height: 36px;
    align-items: center;
    justify-content: center;
  }
</style>
