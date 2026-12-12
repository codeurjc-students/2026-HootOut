import { describe, it, expect, vi, beforeEach } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import { nextTick, ref, type MaybeRefOrGetter, type Ref } from 'vue'
import {
  MAX_EMOJI_SUGGESTIONS,
  useEmojiAutocomplete,
  type EmojiTextField,
} from '@/composables/useEmojiAutocomplete'
import { emojiGroups } from '@/test-utils/emojis'
import type { CustomEmoji, EmojiGroup } from '@/types'

const mocks = vi.hoisted(() => ({ getEmojiGroups: vi.fn() }))
vi.mock('@/services/emoji/EmojiService', async (importOriginal) => {
  const original = await importOriginal<typeof import('@/services/emoji/EmojiService')>()
  return { ...original, default: { getEmojiGroups: mocks.getEmojiGroups } }
})

// The editor, reduced to its text (message) and its caret
function textField(message: Ref<string>) {
  const state = { caret: 0 }
  const field: EmojiTextField = {
    caret: () => state.caret,
    replace(start, end, text) {
      message.value = message.value.slice(0, start) + text + message.value.slice(end)
      state.caret = start + text.length
    },
  }
  return { field, state }
}

function setup(customEmojis: MaybeRefOrGetter<CustomEmoji[]> = []) {
  const message = ref('')
  const { field, state } = textField(message)
  const autocomplete = useEmojiAutocomplete(message, ref(field), customEmojis)

  // What v-model and the input event do when the user writes
  async function type(value: string, caret = value.length) {
    message.value = value
    state.caret = caret
    await autocomplete.onInput()
    await flushPromises()
  }

  function key(name: string) {
    const event = new KeyboardEvent('keydown', { key: name, cancelable: true })
    const handled = autocomplete.onKeydown(event)
    return { handled, prevented: event.defaultPrevented }
  }

  return { message, state, autocomplete, type, key }
}

describe('useEmojiAutocomplete', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    localStorage.clear()
    mocks.getEmojiGroups.mockResolvedValue(emojiGroups())
  })

  it('does not load the emojis until a colon is written', async () => {
    const { type } = setup()

    await type('hello')
    expect(mocks.getEmojiGroups).not.toHaveBeenCalled()

    await type('hello :')
    expect(mocks.getEmojiGroups).toHaveBeenCalledTimes(1)
  })

  it('suggests emojis for the shortcode being written', async () => {
    const { type, autocomplete } = setup()

    await type('hi :thu')

    expect(autocomplete.isOpen.value).toBe(true)
    expect(autocomplete.suggestions.value.map((x) => x.emoji)).toEqual(['👍'])
  })

  it(`suggests at most ${MAX_EMOJI_SUGGESTIONS} emojis`, async () => {
    const many: EmojiGroup[] = [
      {
        id: 'g',
        name: 'G',
        icon: 'a',
        emojis: Array.from({ length: 20 }, (_, i) => ({
          emoji: `e${i}`,
          name: `smile ${i}`,
          shortcode: `smile_${i}`,
        })),
      },
    ]
    mocks.getEmojiGroups.mockResolvedValueOnce(many)
    const { type, autocomplete } = setup()

    await type(':smi')

    expect(autocomplete.suggestions.value).toHaveLength(MAX_EMOJI_SUGGESTIONS)
  })

  it('suggests nothing for one character or a colon inside a word', async () => {
    const { type, autocomplete } = setup()

    await type(':t')
    expect(autocomplete.isOpen.value).toBe(false)

    await type('at 10:30')
    expect(autocomplete.isOpen.value).toBe(false)
  })

  it('closes when the colon is deleted', async () => {
    const { type, autocomplete } = setup()
    await type(':thu')

    await type('thu')

    expect(autocomplete.isOpen.value).toBe(false)
  })

  it('replaces the shortcode with the selected emoji and puts the caret after it', async () => {
    const { type, autocomplete, message, state } = setup()
    await type('hi :thu and more', 7)

    autocomplete.select(autocomplete.suggestions.value[0]!)
    await nextTick()

    expect(message.value).toBe('hi 👍 and more')
    expect(state.caret).toBe(5)
    expect(autocomplete.isOpen.value).toBe(false)
    expect(JSON.parse(localStorage.getItem('hootout.recentEmojis')!)).toEqual(['👍'])
  })

  it('turns a complete :shortcode: into its emoji', async () => {
    const { type, message, autocomplete } = setup()

    await type('good dog :dog_face:')

    expect(message.value).toBe('good dog 🐶')
    expect(autocomplete.isOpen.value).toBe(false)
  })

  it('leaves a complete :shortcode: that does not exist as it is', async () => {
    const { type, message } = setup()

    await type('look :not_an_emoji:')

    expect(message.value).toBe('look :not_an_emoji:')
  })

  describe('keys', () => {
    it('uses no key while closed', () => {
      const { key } = setup()

      expect(key('Enter')).toEqual({ handled: false, prevented: false })
    })

    it('moves the active suggestion with the arrows, going round', async () => {
      const { type, key, autocomplete } = setup()
      await type(':face')
      const count = autocomplete.suggestions.value.length

      expect(key('ArrowDown')).toEqual({ handled: true, prevented: true })
      expect(autocomplete.activeIndex.value).toBe(1)

      key('ArrowUp')
      key('ArrowUp')
      expect(autocomplete.activeIndex.value).toBe(count - 1)
    })

    it.each(['Enter', 'Tab'])('%s selects the active suggestion', async (name) => {
      const { type, key, message } = setup()
      await type(':grinning')
      key('ArrowDown')

      expect(key(name).handled).toBe(true)
      expect(message.value).toBe('😄')
    })

    it('Escape closes the suggestions', async () => {
      const { type, key, autocomplete, message } = setup()
      await type(':thu')

      expect(key('Escape').handled).toBe(true)
      expect(autocomplete.isOpen.value).toBe(false)
      expect(message.value).toBe(':thu')
    })

    it('lets other keys through', async () => {
      const { type, key } = setup()
      await type(':thu')

      expect(key('a')).toEqual({ handled: false, prevented: false })
    })
  })

  it('suggests nothing when the emojis cannot be loaded, and tries again on the next colon', async () => {
    mocks.getEmojiGroups.mockRejectedValueOnce(new Error('network'))
    const { type, autocomplete } = setup()

    await type(':thu')
    expect(autocomplete.isOpen.value).toBe(false)

    await type(':thum')
    expect(mocks.getEmojiGroups).toHaveBeenCalledTimes(2)
    expect(autocomplete.isOpen.value).toBe(true)
  })

  describe('custom emojis of the server', () => {
    const OWL = { id: 'e1', name: 'owl', url: 'https://media.test/owl.png' }
    const GRIN = { id: 'e2', name: 'Grinning_Face', url: 'https://media.test/grin.png' }

    it('suggests the custom emojis first, ignoring case', async () => {
      const { type, autocomplete } = setup([OWL, GRIN])

      await type('hi :grin')

      const items = autocomplete.suggestions.value
      expect(items[0]).toEqual({
        emoji: ':Grinning_Face:',
        name: 'Grinning_Face',
        shortcode: 'Grinning_Face',
        custom: { id: 'e2', url: 'https://media.test/grin.png' },
      })
      expect(items.slice(1).map((x) => x.emoji)).toContain('😀')
      expect(items.length).toBeLessThanOrEqual(MAX_EMOJI_SUGGESTIONS)
    })

    it('selecting a custom emoji writes its token and does not save it as recent', async () => {
      const { type, autocomplete, message, key, state } = setup([OWL])

      await type('hi :ow and more', 6)
      key('Enter')
      await nextTick()

      expect(message.value).toBe('hi <:owl:e1> and more')
      expect(state.caret).toBe('hi <:owl:e1>'.length)
      expect(autocomplete.isOpen.value).toBe(false)
      expect(localStorage.getItem('hootout.recentEmojis')).toBeNull()
    })

    it('a complete ":name:" of a custom emoji becomes the emoji, even if a Unicode emoji has that name', async () => {
      const { type, message, autocomplete } = setup([GRIN])

      await type('hi :grinning_face:')

      // The name of the emoji, not as it was typed
      expect(message.value).toBe('hi <:Grinning_Face:e2>')
      expect(autocomplete.isOpen.value).toBe(false)
      expect(localStorage.getItem('hootout.recentEmojis')).toBeNull()
    })

    it('a ":name:" inside a token is not taken as a shortcode', async () => {
      const { type, message, autocomplete } = setup([OWL])

      await type('<:owl:')

      expect(message.value).toBe('<:owl:')
      expect(autocomplete.isOpen.value).toBe(false)
    })

    it('suggests the custom emojis even if the Unicode ones cannot be loaded', async () => {
      mocks.getEmojiGroups.mockRejectedValue(new Error('offline'))
      const { type, autocomplete } = setup([OWL])

      await type('hi :ow')

      expect(autocomplete.suggestions.value.map((x) => x.emoji)).toEqual([':owl:'])
    })

    it('follows the emojis of a ref when they change', async () => {
      const emojis = ref<CustomEmoji[]>([])
      const { type, autocomplete } = setup(emojis)
      await type('hi :ow')
      expect(autocomplete.suggestions.value).toEqual([])

      emojis.value = [OWL]

      expect(autocomplete.suggestions.value.map((x) => x.emoji)).toEqual([':owl:'])
    })
  })
})
