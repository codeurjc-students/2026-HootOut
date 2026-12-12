import {
  customEmojiToken,
  findCustomEmoji,
  searchCustomEmojis,
  toEmojiItem,
} from '@/services/emoji/customEmojis'
import EmojiService, { findByShortcode, searchEmojis } from '@/services/emoji/EmojiService'
import { addRecentEmoji } from '@/services/emoji/recentEmojis'
import {
  getClosedShortcode,
  getShortcodeQuery,
  type ShortcodeQuery,
} from '@/services/emoji/textInsertion'
import type { CustomEmoji, EmojiGroup, EmojiItem } from '@/types'
import { computed, ref, toValue, type MaybeRefOrGetter, type Ref } from 'vue'

export const MAX_EMOJI_SUGGESTIONS = 8

/** Where the user writes (the message editor): the caret and how to change its text */
export interface EmojiTextField {
  /** Offset of the caret in the text */
  caret(): number
  /** Replaces text[start, end) and leaves the caret after it */
  replace(start: number, end: number, text: string): void
}

/** What is written for an emoji: the emoji, or "<:name:id>" for a custom one */
export function emojiText(item: EmojiItem): string {
  return item.custom ? customEmojiToken({ id: item.custom.id, name: item.name }) : item.emoji
}

/**
 * Suggests emojis while ":shortcode" is written, and turns a complete ":shortcode:" into its
 * emoji. The emoji data is loaded the first time a ":" is written.
 *
 * The custom emojis of the server go first and are written as "<:name:id>", which the editor
 * shows as their image; a custom emoji wins over a Unicode one with the same name.
 */
export function useEmojiAutocomplete(
  message: Ref<string>,
  field: Ref<EmojiTextField | undefined>,
  customEmojis: MaybeRefOrGetter<CustomEmoji[]> = []
) {
  const groups = ref<EmojiGroup[] | null>(null)
  const query = ref<ShortcodeQuery | null>(null)
  const activeIndex = ref(0)
  let loading: Promise<void> | null = null

  const suggestions = computed<EmojiItem[]>(() => {
    if (!query.value) return []
    const custom = searchCustomEmojis(
      toValue(customEmojis),
      query.value.query,
      MAX_EMOJI_SUGGESTIONS
    ).map(toEmojiItem)
    const unicode = groups.value
      ? searchEmojis(groups.value, query.value.query, MAX_EMOJI_SUGGESTIONS)
      : []
    return [...custom, ...unicode].slice(0, MAX_EMOJI_SUGGESTIONS)
  })

  const isOpen = computed(() => suggestions.value.length > 0)

  function ensureLoaded(): Promise<void> {
    if (groups.value) return Promise.resolve()
    if (!loading) {
      loading = EmojiService.getEmojiGroups()
        .then((x) => {
          groups.value = x
        })
        .catch(() => {
          // Without data there are no suggestions; the next ":" tries again
          loading = null
        })
    }
    return loading
  }

  function replace(start: number, end: number, text: string) {
    if (field.value) {
      field.value.replace(start, end, text)
    } else {
      message.value = message.value.slice(0, start) + text + message.value.slice(end)
    }
  }

  function caret(): number {
    return field.value?.caret() ?? message.value.length
  }

  /** Call on every input event of the editor, once its text is in message */
  async function onInput() {
    const value = message.value
    const position = caret()

    if (!value.includes(':')) {
      close()
      return
    }

    // ":name:" of a custom emoji just written: it becomes the emoji
    const closed = getClosedShortcode(value, position)
    const custom = closed && findCustomEmoji(toValue(customEmojis), closed.query)
    if (closed && custom) {
      replace(closed.start, position, customEmojiToken(custom))
      close()
      return
    }

    await ensureLoaded()
    // The text changed while the data was loading: the next input event handles it
    if (message.value !== value) return

    // ":shortcode:" just written: it becomes its emoji
    if (closed && groups.value) {
      const item = findByShortcode(groups.value, closed.query)
      if (item) {
        replace(closed.start, position, item.emoji)
        addRecentEmoji(item.emoji)
        close()
        return
      }
    }

    query.value = getShortcodeQuery(value, position)
    activeIndex.value = 0
  }

  function select(item: EmojiItem) {
    const current = query.value
    if (!current) return
    const end = current.start + current.query.length + 1
    replace(current.start, end, emojiText(item))
    if (!item.custom) addRecentEmoji(item.emoji)
    close()
  }

  /** Call on keydown. Returns true when the key was used by the suggestions */
  function onKeydown(event: KeyboardEvent): boolean {
    if (!isOpen.value) return false
    const count = suggestions.value.length

    switch (event.key) {
      case 'ArrowDown':
        activeIndex.value = (activeIndex.value + 1) % count
        break
      case 'ArrowUp':
        activeIndex.value = (activeIndex.value - 1 + count) % count
        break
      case 'Enter':
      case 'Tab': {
        const item = suggestions.value[activeIndex.value]
        if (item) select(item)
        break
      }
      case 'Escape':
        close()
        break
      default:
        return false
    }
    event.preventDefault()
    return true
  }

  function close() {
    query.value = null
    activeIndex.value = 0
  }

  return { suggestions, activeIndex, isOpen, onInput, onKeydown, select, close }
}
