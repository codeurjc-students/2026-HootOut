import { describe, it, expect } from 'vitest'
import { mount } from '@vue/test-utils'
import CustomEmojiImage from '@/components/shared/emoji/CustomEmojiImage.vue'

describe('CustomEmojiImage.vue', () => {
  it('shows the image with ":name:" as alt and title', () => {
    const wrapper = mount(CustomEmojiImage, {
      props: { name: 'owl', url: 'https://media.test/owl.png' },
    })

    const img = wrapper.find('img.custom-emoji')
    expect(img.attributes('src')).toBe('https://media.test/owl.png')
    expect(img.attributes('alt')).toBe(':owl:')
    expect(img.attributes('title')).toBe(':owl:')
    expect(img.attributes('width')).toBe('22')
    expect(img.attributes('loading')).toBe('lazy')
  })

  it('uses the size it is given', () => {
    const wrapper = mount(CustomEmojiImage, {
      props: { name: 'owl', url: 'https://media.test/owl.png', size: 26 },
    })

    expect(wrapper.find('img').attributes('height')).toBe('26')
  })

  it('without URL (a deleted emoji) shows ":name:" as text', () => {
    const wrapper = mount(CustomEmojiImage, { props: { name: 'owl' } })

    expect(wrapper.find('img').exists()).toBe(false)
    expect(wrapper.find('.emoji-text').text()).toBe(':owl:')
  })

  it('shows the name as text when the image fails, and tries again with another URL', async () => {
    const wrapper = mount(CustomEmojiImage, {
      props: { name: 'owl', url: 'https://media.test/expired.png' },
    })

    await wrapper.find('img').trigger('error')
    expect(wrapper.find('.emoji-text').text()).toBe(':owl:')

    await wrapper.setProps({ url: 'https://media.test/new.png' })
    expect(wrapper.find('img').attributes('src')).toBe('https://media.test/new.png')
  })
})
