import { findCustomEmoji, searchCustomEmojis, toEmojiItem } from '@/services/emoji/customEmojis'
import EmojiService, { findByShortcode, searchEmojis } from '@/services/emoji/EmojiService'
import { addRecentEmoji } from '@/services/emoji/recentEmojis'
import {
  getClosedShortcode,
  getShortcodeQuery,
  replaceRange,
  type ShortcodeQuery,
  type TextEdit,
} from '@/services/emoji/textInsertion'
import type { CustomEmoji, EmojiGroup, EmojiItem } from '@/types'
import { computed, nextTick, ref, toValue, type MaybeRefOrGetter, type Ref } from 'vue'

export const MAX_EMOJI_SUGGESTIONS = 8

/**
 * Suggests emojis while ":shortcode" is written in the input, and turns a complete
 * ":shortcode:" into its emoji. The emoji data is loaded the first time a ":" is written.
 *
 * The custom emojis of the server go first. They stay as ":name:" in the input and become
 * "<:name:id>" when the message is sent; a custom emoji wins over a Unicode one with the same name.
 */
export function useEmojiAutocomplete(
  message: Ref<string>,
  input: Ref<HTMLInputElement | undefined>,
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

  function applyEdit(edit: TextEdit) {
    message.value = edit.value
    nextTick(() => {
      const el = input.value
      if (!el) return
      el.value = edit.value
      el.setSelectionRange(edit.caret, edit.caret)
    })
  }

  function caret(): number {
    return input.value?.selectionStart ?? message.value.length
  }

  /** Call on every input event of the message input */
  async function onInput() {
    const value = input.value?.value ?? message.value
    const position = caret()

    if (!value.includes(':')) {
      close()
      return
    }

    // ":name:" of a custom emoji just written: it stays as it is until the message is sent
    const closed = getClosedShortcode(value, position)
    if (closed && findCustomEmoji(toValue(customEmojis), closed.query)) {
      close()
      return
    }

    await ensureLoaded()

    // ":shortcode:" just written: it becomes its emoji
    if (closed && groups.value) {
      const item = findByShortcode(groups.value, closed.query)
      if (item) {
        applyEdit(replaceRange(value, closed.start, position, item.emoji))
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
    applyEdit(replaceRange(message.value, current.start, end, item.emoji))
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
