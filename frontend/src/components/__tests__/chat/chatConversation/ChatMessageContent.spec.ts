import { describe, it, expect } from 'vitest'
import { mount } from '@vue/test-utils'
import MessageContent from '@/components/chat/chatConversation/MessageContent.vue'

describe('MessageContent.vue', () => {
  it('shows a message without emojis as text', () => {
    const wrapper = mount(MessageContent, { props: { content: 'hello world' } })

    expect(wrapper.text()).toBe('hello world')
    expect(wrapper.findAll('img')).toHaveLength(0)
  })

  it('shows each emoji as an image in its place', () => {
    const wrapper = mount(MessageContent, { props: { content: 'hi 👋 all 👍🏽' } })

    const html = wrapper.html()
    expect(wrapper.findAll('img').map((x) => x.attributes('alt'))).toEqual(['👋', '👍🏽'])
    expect(html.indexOf('hi')).toBeLessThan(html.indexOf('alt="👋"'))
    expect(html.indexOf('all')).toBeLessThan(html.indexOf('alt="👍🏽"'))
  })

  it('shows HTML in the message as text, never as HTML', () => {
    const wrapper = mount(MessageContent, {
      props: { content: '<img src=x onerror=alert(1)> 😀 <b>bold</b>' },
    })

    expect(wrapper.text()).toContain('<img src=x onerror=alert(1)>')
    expect(wrapper.text()).toContain('<b>bold</b>')
    expect(wrapper.find('b').exists()).toBe(false)
    expect(wrapper.findAll('img').map((x) => x.attributes('alt'))).toEqual(['😀'])
  })

  it.each([null, undefined, ''])('shows nothing for %s', (content) => {
    const wrapper = mount(MessageContent, { props: { content } })

    expect(wrapper.text()).toBe('')
  })

  describe('custom emojis', () => {
    const ID = '0193a3c4-5b6e-7c8d-9e0f-1a2b3c4d5e6f'
    const OWL = { id: ID, name: 'owl', url: 'https://media.test/owl.png' }

    it('shows a custom emoji of the message as an image in its place', () => {
      const wrapper = mount(MessageContent, {
        props: { content: `hi <:owl:${ID}> 👋`, customEmojis: [OWL] },
      })

      const imgs = wrapper.findAll('img')
      expect(imgs.map((x) => x.attributes('alt'))).toEqual([':owl:', '👋'])
      expect(imgs[0]!.attributes('src')).toBe('https://media.test/owl.png')
      expect(wrapper.text()).toContain('hi')
      expect(wrapper.text()).not.toContain(ID)
    })

    it('uses the current name of the emoji', () => {
      const wrapper = mount(MessageContent, {
        props: { content: `<:old_name:${ID}>`, customEmojis: [OWL] },
      })

      expect(wrapper.find('img').attributes('alt')).toBe(':owl:')
    })

    it('shows ":name:" as text when the emoji is not in the message (deleted)', () => {
      const wrapper = mount(MessageContent, { props: { content: `look <:owl:${ID}>` } })

      expect(wrapper.find('img').exists()).toBe(false)
      expect(wrapper.text()).toBe('look :owl:')
    })

    it('finds the emoji whatever the case of the id', () => {
      const wrapper = mount(MessageContent, {
        props: {
          content: `<:owl:${ID.toUpperCase()}>`,
          customEmojis: [{ ...OWL, id: ID.toUpperCase() }],
        },
      })

      expect(wrapper.find('img').attributes('alt')).toBe(':owl:')
    })
  })
})
