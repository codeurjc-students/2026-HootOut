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
})
