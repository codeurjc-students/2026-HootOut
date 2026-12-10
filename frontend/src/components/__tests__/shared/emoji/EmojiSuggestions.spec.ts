import { describe, it, expect } from 'vitest'
import { mount } from '@vue/test-utils'
import EmojiSuggestions from '@/components/shared/emoji/EmojiSuggestions.vue'
import { emojiGroups } from '@/test-utils/emojis'

const suggestions = emojiGroups()[1]!.emojis

describe('EmojiSuggestions.vue', () => {
  it('lists each suggestion with its emoji and its shortcode', () => {
    const wrapper = mount(EmojiSuggestions, { props: { suggestions, activeIndex: 0 } })

    const items = wrapper.findAll('[role="option"]')
    expect(items).toHaveLength(3)
    expect(items[0]!.find('img').attributes('alt')).toBe('👋')
    expect(items[0]!.text()).toContain(':waving_hand:')
  })

  it('marks the active suggestion', () => {
    const wrapper = mount(EmojiSuggestions, { props: { suggestions, activeIndex: 1 } })

    const selected = wrapper.findAll('[role="option"]').map((x) => x.attributes('aria-selected'))
    expect(selected).toEqual(['false', 'true', 'false'])
  })

  it('emits the suggestion on mousedown, without taking the focus from the input', async () => {
    const wrapper = mount(EmojiSuggestions, { props: { suggestions, activeIndex: 0 } })

    const event = new MouseEvent('mousedown', { cancelable: true })
    wrapper.findAll('[role="option"]')[1]!.element.dispatchEvent(event)

    expect(event.defaultPrevented).toBe(true)
    expect(wrapper.emitted('select')).toEqual([[suggestions[1]]])
  })
})
