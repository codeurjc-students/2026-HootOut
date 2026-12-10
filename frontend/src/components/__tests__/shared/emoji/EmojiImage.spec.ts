import { describe, it, expect } from 'vitest'
import { mount } from '@vue/test-utils'
import EmojiImage from '@/components/shared/emoji/EmojiImage.vue'

describe('EmojiImage.vue', () => {
  it('shows the image of the emoji, with the emoji as alt', () => {
    const wrapper = mount(EmojiImage, { props: { emoji: '😀' } })

    const img = wrapper.find('img')
    expect(img.attributes('src')).toBe('/emoji/1f600.png')
    expect(img.attributes('alt')).toBe('😀')
    expect(img.attributes('loading')).toBe('lazy')
    expect(img.attributes('draggable')).toBe('false')
  })

  it('is 22px by default, or the given size', () => {
    expect(
      mount(EmojiImage, { props: { emoji: '😀' } })
        .find('img')
        .attributes('width')
    ).toBe('22')

    const img = mount(EmojiImage, { props: { emoji: '😀', size: 32 } }).find('img')
    expect(img.attributes('width')).toBe('32')
    expect(img.attributes('height')).toBe('32')
  })

  it('shows the emoji as text when the image cannot be loaded', async () => {
    const wrapper = mount(EmojiImage, { props: { emoji: '🫩' } })

    await wrapper.find('img').trigger('error')

    expect(wrapper.find('img').exists()).toBe(false)
    expect(wrapper.find('.emoji-text').text()).toBe('🫩')
  })

  it('tries the image again when the emoji changes', async () => {
    const wrapper = mount(EmojiImage, { props: { emoji: '🫩' } })
    await wrapper.find('img').trigger('error')

    await wrapper.setProps({ emoji: '😀' })

    expect(wrapper.find('img').attributes('alt')).toBe('😀')
  })
})
