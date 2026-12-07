import { describe, it, expect, beforeEach } from 'vitest'
import { mount, RouterLinkStub, type VueWrapper } from '@vue/test-utils'
import { defineComponent, h, nextTick } from 'vue'
import { createPinia, setActivePinia, type Pinia } from 'pinia'
import ChatConversationView from '@/components/chat/ChatConversationView.vue'
import ChatInfo from '@/components/chat/chatConversation/ChatInfo.vue'
import { ServerPermissionType } from '@/types'
import { ALL_PERMISSIONS, permissionName, setPermissions } from '@/test-utils/permissions'

// ---------- stubs ----------

// The messages and the message bar use the stores: they have their own tests
const ChatMessagesStub = defineComponent({
  name: 'ChatMessages',
  setup: () => () => h('div', { class: 'chat-messages-stub' }),
})
const ChatMessageBarStub = defineComponent({
  name: 'ChatMessageBar',
  props: { chatName: String },
  setup: () => () => h('div', { class: 'chat-message-bar-stub' }),
})

// ---------- helpers ----------

const backLink = { name: 'server', params: { serverId: 's1' } }

let pinia: Pinia

// A channel of a server by default. The permissions are the ones of beforeEach (SendMessages)
// unless the test sets others
function mountView(chatName?: string, isDirectConversation = false) {
  return mount(ChatConversationView, {
    props: { chatName, backLink, isDirectConversation },
    global: {
      plugins: [pinia],
      stubs: {
        RouterLink: RouterLinkStub,
        ChatMessages: ChatMessagesStub,
        ChatMessageBar: ChatMessageBarStub,
      },
    },
  })
}

const chat = (wrapper: VueWrapper) => wrapper.find('#chat')

// ---------- tests ----------

describe('ChatConversationView.vue', () => {
  beforeEach(() => {
    pinia = createPinia()
    setActivePinia(pinia)
    setPermissions(ServerPermissionType.SendMessages)
  })

  describe('without a chat', () => {
    it.each([
      ['no chat name', undefined],
      ['an empty chat name', ''],
    ])('asks to start a chat when there is %s', (_, chatName) => {
      const wrapper = mountView(chatName)

      expect(chat(wrapper).exists()).toBe(false)
      expect(wrapper.text()).toBe('Start a new chat')
      expect(wrapper.findComponent(ChatMessagesStub).exists()).toBe(false)
      expect(wrapper.findComponent(ChatMessageBarStub).exists()).toBe(false)
    })
  })

  describe('with a chat', () => {
    it('shows the chat info, the messages and the message bar', () => {
      const wrapper = mountView('general')

      expect(chat(wrapper).exists()).toBe(true)
      expect(wrapper.text()).not.toContain('Start a new chat')
      expect(wrapper.findComponent(ChatInfo).exists()).toBe(true)
      expect(wrapper.findComponent(ChatMessagesStub).exists()).toBe(true)
      expect(wrapper.findComponent(ChatMessageBarStub).exists()).toBe(true)
    })

    it('passes the chat name and the back link to the chat info', () => {
      const wrapper = mountView('general')

      expect(wrapper.findComponent(ChatInfo).props()).toEqual({ chatName: 'general', backLink })
    })

    it('passes the chat name to the message bar', () => {
      const wrapper = mountView('general')

      expect(wrapper.findComponent(ChatMessageBarStub).props('chatName')).toBe('general')
    })

    it('shows the chat when a chat name arrives later', async () => {
      const wrapper = mountView(undefined)

      await wrapper.setProps({ chatName: 'general' })

      expect(chat(wrapper).exists()).toBe(true)
    })
  })

  it('keeps the classes given by the parent in both cases', async () => {
    const wrapper = mount(ChatConversationView, {
      props: { backLink, chatName: 'test', isDirectConversation: false },
      attrs: { class: 'view-chat' },
      global: {
        plugins: [pinia],
        stubs: {
          RouterLink: RouterLinkStub,
          ChatMessages: ChatMessagesStub,
          ChatMessageBar: ChatMessageBarStub,
        },
      },
    })
    expect(wrapper.classes()).toContain('view-chat')

    await wrapper.setProps({ chatName: 'general' })
    expect(chat(wrapper).classes()).toContain('view-chat')
  })

  describe('permissions', () => {
    const messageBar = (wrapper: VueWrapper) => wrapper.findComponent(ChatMessageBarStub)

    it('a user without permissions sees the messages of a channel, but not the message bar', () => {
      setPermissions()

      const wrapper = mountView('general')

      expect(wrapper.findComponent(ChatInfo).exists()).toBe(true)
      expect(wrapper.findComponent(ChatMessagesStub).exists()).toBe(true)
      expect(messageBar(wrapper).exists()).toBe(false)
    })

    it('a user with SendMessages sees the message bar', () => {
      setPermissions(ServerPermissionType.SendMessages)

      const wrapper = mountView('general')

      expect(messageBar(wrapper).exists()).toBe(true)
    })

    it.each(
      ALL_PERMISSIONS.filter((p) => p != ServerPermissionType.SendMessages).map((p) => [
        permissionName(p),
        p,
      ])
    )('a user with only %s does not see the message bar', (_, permission) => {
      setPermissions(permission as ServerPermissionType)

      const wrapper = mountView('general')

      expect(messageBar(wrapper).exists()).toBe(false)
    })

    it('an admin (all the permissions) sees the message bar', () => {
      setPermissions(...ALL_PERMISSIONS)

      expect(messageBar(mountView('general')).exists()).toBe(true)
    })

    it('a direct conversation always has the message bar: server permissions do not apply', () => {
      setPermissions()

      const wrapper = mountView('friend', true)

      expect(messageBar(wrapper).exists()).toBe(true)
    })

    it('hides the message bar when SendMessages is lost with the channel open', async () => {
      const wrapper = mountView('general')

      setPermissions(ServerPermissionType.CreateChannels)
      await nextTick()

      expect(messageBar(wrapper).exists()).toBe(false)
      expect(wrapper.findComponent(ChatMessagesStub).exists()).toBe(true)
    })

    it('shows the message bar when SendMessages is granted with the channel open', async () => {
      setPermissions()
      const wrapper = mountView('general')

      setPermissions(ServerPermissionType.SendMessages)
      await nextTick()

      expect(messageBar(wrapper).exists()).toBe(true)
    })
  })
})
