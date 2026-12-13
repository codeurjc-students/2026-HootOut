import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { mount, flushPromises, type VueWrapper } from '@vue/test-utils'
import { defineComponent, h } from 'vue'
import { createPinia, setActivePinia, type Pinia } from 'pinia'
import ChatMessageBar from '@/components/chat/chatConversation/ChatMessageBar.vue'
import { emojiGroups } from '@/test-utils/emojis'
import { conversationStore } from '@/stores/conversation'
import { serverInfoStore } from '@/stores/serverInfo'
import { serverEmoji } from '@/test-utils/serverEmojis'
import { serverSticker } from '@/test-utils/serverStickers'
import { editorCaret, editorValue, typeInEditor } from '@/test-utils/messageEditor'
import { MAX_MESSAGE_LENGTH } from '@/services/chatMessage/messageRules'
import {
  ChatMessageType,
  WSMessageType,
  type ChatMessage,
  type PageResult,
  type UploadFileResponse,
  type WebSocketMessage,
} from '@/types'

// ---------- mocks ----------

const mocks = vi.hoisted(() => ({
  messageService: { getMessagesByConversationId: vi.fn() },
  mediaFileService: { uploadFile: vi.fn() },
  ws: {
    subscribe: vi.fn(),
    unsubscribe: vi.fn(),
    addPendingSubscription: vi.fn(),
    sendMessage: vi.fn(),
  },
}))
vi.mock('@/services/chatMessage/ChatMessageService', () => ({ default: mocks.messageService }))
vi.mock('@/services/mediaFile/MediaFileService', () => ({ default: mocks.mediaFileService }))
vi.mock('@/services/common/websocketsMessage/WebSocketsMessageService', () => ({
  default: mocks.ws,
}))

const emojiMocks = vi.hoisted(() => ({ getEmojiGroups: vi.fn() }))
vi.mock('@/services/emoji/EmojiService', async (importOriginal) => {
  const original = await importOriginal<typeof import('@/services/emoji/EmojiService')>()
  return { ...original, default: { getEmojiGroups: emojiMocks.getEmojiGroups } }
})

const serverEmojiMocks = vi.hoisted(() => ({
  getServerEmojis: vi.fn(),
  createServerEmoji: vi.fn(),
  updateServerEmoji: vi.fn(),
  deleteServerEmoji: vi.fn(),
}))
vi.mock('@/services/serverEmoji/ServerEmojiService', () => ({ default: serverEmojiMocks }))

const serverStickerMocks = vi.hoisted(() => ({
  getServerStickers: vi.fn(),
  createServerSticker: vi.fn(),
  updateServerSticker: vi.fn(),
  deleteServerSticker: vi.fn(),
}))
vi.mock('@/services/serverSticker/ServerStickerService', () => ({ default: serverStickerMocks }))

const { ws, mediaFileService } = mocks

// ---------- stubs ----------

const FilePreviewListStub = defineComponent({
  name: 'FilePreviewList',
  props: { files: Array, canRemove: Boolean },
  emits: ['remove'],
  setup: () => () => h('div', { class: 'file-preview-list-stub' }),
})

// ---------- helpers ----------

// A promise the test resolves or rejects when it wants
function deferred<T>() {
  let resolve!: (value: T) => void
  let reject!: (reason: unknown) => void
  const promise = new Promise<T>((res, rej) => {
    resolve = res
    reject = rej
  })
  return { promise, resolve, reject }
}

// wsMessageService.sendMessage returns the id of the sent message and a promise for its ack
function mockSend(id = 'ack-1') {
  const ack = deferred<WebSocketMessage>()
  ws.sendMessage.mockReturnValueOnce({ id, promise: ack.promise })
  return ack
}

// The ack the server sends back: the saved message, replying to the sent one
function ackFor(id: string, saved: Partial<ChatMessage>): WebSocketMessage {
  return {
    replyTo: id,
    channel: 'conv-1',
    type: WSMessageType.ChatMessage,
    payload: JSON.stringify(saved),
  }
}

function uploaded(id: string): UploadFileResponse {
  return {
    id,
    contentType: 'image/png',
    fileName: `${id}.png`,
    bytesSize: 10,
    url: `https://files/${id}`,
  }
}

let pinia: Pinia

async function openConversation(conversationId = 'conv-1') {
  const store = conversationStore()
  mocks.messageService.getMessagesByConversationId.mockResolvedValueOnce({
    items: [],
    next: null,
    total: 0,
    pageSize: 20,
  } satisfies PageResult<ChatMessage>)
  await store.selectConversation(conversationId)
  vi.clearAllMocks()
  return store
}

// Attached to the document: the editor needs the focus and the selection of the page
const mounted: VueWrapper[] = []
function mountBar(chatName = 'general') {
  const wrapper = mount(ChatMessageBar, {
    props: { chatName },
    attachTo: document.body,
    global: { plugins: [pinia], stubs: { FilePreviewList: FilePreviewListStub } },
  })
  mounted.push(wrapper)
  return wrapper
}

const input = (wrapper: VueWrapper) => wrapper.find<HTMLElement>('#message-input')
const inputValue = (wrapper: VueWrapper) => editorValue(input(wrapper).element)
const fileInput = (wrapper: VueWrapper) => wrapper.find<HTMLInputElement>('#file-input')
const sendButton = (wrapper: VueWrapper) =>
  wrapper.find<HTMLButtonElement>('button[aria-label="Send message"]')
const attachButton = (wrapper: VueWrapper) =>
  wrapper.find<HTMLButtonElement>('button[aria-label="Attach file"]')
const preview = (wrapper: VueWrapper) => wrapper.findComponent(FilePreviewListStub)

async function write(wrapper: VueWrapper, text: string) {
  typeInEditor(input(wrapper).element, text)
  await flushPromises()
}

async function pressEnter(wrapper: VueWrapper) {
  await input(wrapper).trigger('keydown', { key: 'Enter' })
  await flushPromises()
}

// jsdom does not let tests pick files: the input gets a FileList-like object
async function chooseFile(wrapper: VueWrapper, file: File | null) {
  const files = file ? { 0: file, length: 1, item: () => file } : { length: 0, item: () => null }
  Object.defineProperty(fileInput(wrapper).element, 'files', { value: files, configurable: true })
  await fileInput(wrapper).trigger('change')
  await flushPromises()
}

const photo = () => new File(['x'], 'photo.png', { type: 'image/png' })

// ---------- tests ----------

describe('ChatMessageBar.vue', () => {
  beforeEach(() => {
    pinia = createPinia()
    setActivePinia(pinia)
    vi.resetAllMocks()
    // A text with ":" makes the autocomplete load the emoji data
    emojiMocks.getEmojiGroups.mockResolvedValue(emojiGroups())
  })

  afterEach(() => {
    mounted.splice(0).forEach((wrapper) => wrapper.unmount())
  })

  describe('input', () => {
    it('invites to write a message to the chat', () => {
      const wrapper = mountBar('general')

      expect(input(wrapper).attributes('data-placeholder')).toBe('Write a message to general')
      expect(input(wrapper).attributes('aria-label')).toBe('Write a message')
    })

    it('has labelled buttons to attach a file and to send', () => {
      const wrapper = mountBar()

      expect(attachButton(wrapper).attributes('type')).toBe('button')
      expect(sendButton(wrapper).attributes('type')).toBe('button')
      expect(sendButton(wrapper).attributes('id')).toBe('wsmessage-btn')
    })

    it.each([
      ['empty', ''],
      ['only spaces', '   '],
    ])('disables the send button when the message is %s', async (_, text) => {
      const wrapper = mountBar()

      await write(wrapper, text)

      expect(sendButton(wrapper).element.disabled).toBe(true)
    })

    it('enables the send button when there is a message', async () => {
      const wrapper = mountBar()

      await write(wrapper, 'hello')

      expect(sendButton(wrapper).element.disabled).toBe(false)
    })
  })

  describe('send', () => {
    it('sends the trimmed message to the open conversation when Enter is pressed', async () => {
      await openConversation('conv-1')
      mockSend()
      const wrapper = mountBar()

      await write(wrapper, '  hello  ')
      await pressEnter(wrapper)

      expect(ws.sendMessage).toHaveBeenCalledExactlyOnceWith('conv-1', {
        content: 'hello',
        attachments: [],
      })
    })

    it('sends the message when the send button is clicked', async () => {
      await openConversation()
      mockSend()
      const wrapper = mountBar()

      await write(wrapper, 'hello')
      await sendButton(wrapper).trigger('click')
      await flushPromises()

      expect(ws.sendMessage).toHaveBeenCalledTimes(1)
    })

    it('empties the input at once and shows the message as pending until the ack', async () => {
      const store = await openConversation()
      mockSend('ack-1')
      const wrapper = mountBar()

      await write(wrapper, 'hello')
      await pressEnter(wrapper)

      expect(inputValue(wrapper)).toBe('')
      const pendingMessage = store.pendingMessages['conv-1']!['ack-1']!
      expect(pendingMessage.content).toBe('hello')
      expect(new Date(pendingMessage.createdAt!).getTime()).not.toBeNaN()
    })

    it('replaces the pending message with the saved one when the ack arrives', async () => {
      const store = await openConversation()
      const ack = mockSend('ack-1')
      const wrapper = mountBar()
      await write(wrapper, 'hello')
      await pressEnter(wrapper)

      ack.resolve(ackFor('ack-1', { id: 'saved-1', content: 'hello' }))
      await flushPromises()

      expect(store.pendingMessages['conv-1']).toEqual({})
      expect(store.currentMessages).toEqual([{ id: 'saved-1', content: 'hello' }])
    })

    it('does nothing, and keeps the text, when no conversation is open', async () => {
      const wrapper = mountBar()

      await write(wrapper, 'hello')
      await pressEnter(wrapper)

      expect(ws.sendMessage).not.toHaveBeenCalled()
      expect(inputValue(wrapper)).toBe('hello')
    })

    it.each([
      ['empty', ''],
      ['only spaces', '   '],
    ])('does nothing when the message is %s', async (_, text) => {
      await openConversation()
      const wrapper = mountBar()

      await write(wrapper, text)
      await pressEnter(wrapper)

      expect(ws.sendMessage).not.toHaveBeenCalled()
    })

    it('lets the user send another message while the first one waits for its ack', async () => {
      const store = await openConversation()
      mockSend('ack-1')
      mockSend('ack-2')
      const wrapper = mountBar()

      await write(wrapper, 'one')
      await pressEnter(wrapper)
      await write(wrapper, 'two')
      await pressEnter(wrapper)

      expect(Object.keys(store.pendingMessages['conv-1']!)).toEqual(['ack-1', 'ack-2'])
    })
  })

  describe('when sending fails', () => {
    it('removes the pending message and puts the text back when the ack fails', async () => {
      const store = await openConversation()
      const ack = mockSend('ack-1')
      const wrapper = mountBar()
      await write(wrapper, 'hello')
      await pressEnter(wrapper)

      ack.reject(new Error('No ack within 5000ms'))
      await flushPromises()

      expect(store.pendingMessages['conv-1']).toEqual({})
      expect(store.currentMessages).toEqual([])
      expect(inputValue(wrapper)).toBe('hello')
    })

    it('puts the text back when the message cannot be sent at all', async () => {
      const store = await openConversation()
      ws.sendMessage.mockImplementationOnce(() => {
        throw new Error('WebSocket is not connected')
      })
      const wrapper = mountBar()

      await write(wrapper, 'hello')
      await pressEnter(wrapper)

      expect(store.pendingMessages['conv-1']).toEqual({})
      expect(inputValue(wrapper)).toBe('hello')
    })

    it('does not overwrite what the user wrote in the meantime', async () => {
      await openConversation()
      const ack = mockSend('ack-1')
      const wrapper = mountBar()
      await write(wrapper, 'hello')
      await pressEnter(wrapper)
      await write(wrapper, 'new text')

      ack.reject(new Error('Connection closed'))
      await flushPromises()

      expect(inputValue(wrapper)).toBe('new text')
    })
  })

  describe('one line and the length limit', () => {
    const counter = (wrapper: VueWrapper) => wrapper.find('#message-length')

    it('Enter never writes a line break, and Shift+Enter does not send', async () => {
      await openConversation()
      const wrapper = mountBar()
      await write(wrapper, 'hello')

      const shiftEnter = new KeyboardEvent('keydown', {
        key: 'Enter',
        shiftKey: true,
        cancelable: true,
      })
      input(wrapper).element.dispatchEvent(shiftEnter)
      await flushPromises()

      expect(shiftEnter.defaultPrevented).toBe(true)
      expect(ws.sendMessage).not.toHaveBeenCalled()
      expect(inputValue(wrapper)).toBe('hello')
    })

    it(`shows the length close to the limit and does not send over ${MAX_MESSAGE_LENGTH}`, async () => {
      await openConversation('conv-1')
      mockSend()
      const wrapper = mountBar()

      await write(wrapper, 'a'.repeat(MAX_MESSAGE_LENGTH - 600))
      expect(counter(wrapper).exists()).toBe(false)

      await write(wrapper, 'a'.repeat(MAX_MESSAGE_LENGTH))
      expect(counter(wrapper).text()).toBe(`${MAX_MESSAGE_LENGTH} / ${MAX_MESSAGE_LENGTH}`)
      expect(sendButton(wrapper).element.disabled).toBe(false)

      // An emoji counts its UTF-16 units: 😀 is 2
      await write(wrapper, 'a'.repeat(MAX_MESSAGE_LENGTH - 1) + '😀')
      expect(counter(wrapper).text()).toBe(`${MAX_MESSAGE_LENGTH + 1} / ${MAX_MESSAGE_LENGTH}`)
      expect(counter(wrapper).classes()).toContain('color-warning')
      expect(sendButton(wrapper).element.disabled).toBe(true)
      await pressEnter(wrapper)
      expect(ws.sendMessage).not.toHaveBeenCalled()
    })

    it('counts a custom emoji by its token, which is what is sent', async () => {
      const owl = serverEmoji('0193a3c4-5b6e-7c8d-9e0f-1a2b3c4d5e6f', 'owl')
      serverEmojiMocks.getServerEmojis.mockResolvedValue([owl])
      const serverInfo = serverInfoStore()
      serverInfo.currentServer = { id: 's1', name: 'Owls' } as never
      serverInfo.currentChatChannel = { id: 'ch1', chatConversationId: 'conv-1' } as never
      await openConversation('conv-1')
      const wrapper = mountBar()
      await flushPromises()

      const token = `<:owl:${owl.id}>`
      await write(wrapper, 'a'.repeat(MAX_MESSAGE_LENGTH - token.length + 1) + token)

      expect(counter(wrapper).text()).toBe(`${MAX_MESSAGE_LENGTH + 1} / ${MAX_MESSAGE_LENGTH}`)
      expect(sendButton(wrapper).element.disabled).toBe(true)
    })
  })

  describe('attachments', () => {
    it('opens the file picker when the attach button is clicked', async () => {
      const wrapper = mountBar()
      const click = vi.spyOn(fileInput(wrapper).element, 'click').mockImplementation(() => {})

      await attachButton(wrapper).trigger('click')

      expect(click).toHaveBeenCalledTimes(1)
    })

    it('uploads the chosen file and shows it in the preview, ready to remove', async () => {
      mediaFileService.uploadFile.mockResolvedValue(uploaded('f1'))
      const wrapper = mountBar()
      const file = photo()

      await chooseFile(wrapper, file)

      expect(mediaFileService.uploadFile).toHaveBeenCalledExactlyOnceWith(file)
      expect(preview(wrapper).props('files')).toEqual([
        {
          mediaFileId: 'f1',
          contentType: 'image/png',
          url: 'https://files/f1',
          fileName: 'f1.png',
        },
      ])
      expect(preview(wrapper).props('canRemove')).toBe(true)
    })

    it('empties the file input so the same file can be chosen again', async () => {
      mediaFileService.uploadFile.mockResolvedValue(uploaded('f1'))
      const wrapper = mountBar()
      const setValue = vi.spyOn(fileInput(wrapper).element, 'value', 'set')

      await chooseFile(wrapper, photo())

      expect(setValue).toHaveBeenLastCalledWith('')
    })

    it('does nothing when no file was chosen', async () => {
      const wrapper = mountBar()

      await chooseFile(wrapper, null)

      expect(mediaFileService.uploadFile).not.toHaveBeenCalled()
      expect(preview(wrapper).exists()).toBe(false)
    })

    it('adds nothing when the upload returns no file', async () => {
      mediaFileService.uploadFile.mockResolvedValue(undefined)
      const wrapper = mountBar()

      await chooseFile(wrapper, photo())

      expect(preview(wrapper).exists()).toBe(false)
    })

    it('adds nothing, and lets the user try again, when the upload fails', async () => {
      mediaFileService.uploadFile.mockRejectedValue(new Error('Too large'))
      const wrapper = mountBar()

      await chooseFile(wrapper, photo())

      expect(preview(wrapper).exists()).toBe(false)
      expect(attachButton(wrapper).element.disabled).toBe(false)
    })

    it('removes a file when the preview asks for it', async () => {
      mediaFileService.uploadFile
        .mockResolvedValueOnce(uploaded('f1'))
        .mockResolvedValueOnce(uploaded('f2'))
      const wrapper = mountBar()
      await chooseFile(wrapper, photo())
      await chooseFile(wrapper, photo())

      preview(wrapper).vm.$emit('remove', { mediaFileId: 'f1' })
      await flushPromises()

      expect(
        (preview(wrapper).props('files') as { mediaFileId: string }[]).map((f) => f.mediaFileId)
      ).toEqual(['f2'])
    })

    it('blocks sending and attaching while a file is uploading', async () => {
      await openConversation()
      const upload = deferred<UploadFileResponse>()
      mediaFileService.uploadFile.mockReturnValue(upload.promise)
      const wrapper = mountBar()
      await write(wrapper, 'look at this')

      await chooseFile(wrapper, photo())
      expect(sendButton(wrapper).element.disabled).toBe(true)
      expect(attachButton(wrapper).element.disabled).toBe(true)
      await pressEnter(wrapper)
      expect(ws.sendMessage).not.toHaveBeenCalled()

      upload.resolve(uploaded('f1'))
      await flushPromises()
      expect(sendButton(wrapper).element.disabled).toBe(false)
    })

    it('can send a message with only attachments', async () => {
      await openConversation()
      mediaFileService.uploadFile.mockResolvedValue(uploaded('f1'))
      mockSend()
      const wrapper = mountBar()
      await chooseFile(wrapper, photo())

      expect(sendButton(wrapper).element.disabled).toBe(false)
      await pressEnter(wrapper)

      expect(ws.sendMessage).toHaveBeenCalledExactlyOnceWith('conv-1', {
        content: '',
        attachments: [{ mediaFileId: 'f1' }],
      })
    })

    it('sends only the id of each attachment and removes them from the preview at once', async () => {
      await openConversation()
      mediaFileService.uploadFile
        .mockResolvedValueOnce(uploaded('f1'))
        .mockResolvedValueOnce(uploaded('f2'))
      mockSend()
      const wrapper = mountBar()
      await chooseFile(wrapper, photo())
      await chooseFile(wrapper, photo())

      await write(wrapper, 'photos')
      await pressEnter(wrapper)

      expect(ws.sendMessage).toHaveBeenCalledExactlyOnceWith('conv-1', {
        content: 'photos',
        attachments: [{ mediaFileId: 'f1' }, { mediaFileId: 'f2' }],
      })
      expect(preview(wrapper).exists()).toBe(false)
    })

    it('puts the attachments back when sending fails', async () => {
      await openConversation()
      mediaFileService.uploadFile
        .mockResolvedValueOnce(uploaded('f1'))
        .mockResolvedValueOnce(uploaded('f2'))
      const ack = mockSend()
      const wrapper = mountBar()
      await chooseFile(wrapper, photo())
      await pressEnter(wrapper)
      // A new file attached while the first message waits for its ack
      await chooseFile(wrapper, photo())

      ack.reject(new Error('Connection closed'))
      await flushPromises()

      expect(
        (preview(wrapper).props('files') as { mediaFileId: string }[]).map((f) => f.mediaFileId)
      ).toEqual(['f1', 'f2'])
    })
  })

  describe('emojis', () => {
    const emojiButton = (wrapper: VueWrapper) =>
      wrapper.find<HTMLButtonElement>('button[aria-label="Emojis"]')
    const picker = (wrapper: VueWrapper) => wrapper.find('#emoji-picker')
    const suggestions = (wrapper: VueWrapper) =>
      wrapper.findAll('#emoji-suggestions [role="option"]')

    // What the browser does when the user writes: the value, the caret and the input event
    async function typeAt(wrapper: VueWrapper, text: string, caret = text.length) {
      typeInEditor(input(wrapper).element, text, caret)
      await flushPromises()
    }

    beforeEach(() => {
      localStorage.clear()
      emojiMocks.getEmojiGroups.mockResolvedValue(emojiGroups())
    })

    it('has a labelled button that opens and closes the emoji picker', async () => {
      const wrapper = mountBar()
      expect(picker(wrapper).exists()).toBe(false)
      expect(emojiButton(wrapper).attributes('aria-expanded')).toBe('false')

      await emojiButton(wrapper).trigger('click')
      await flushPromises()
      expect(picker(wrapper).exists()).toBe(true)
      expect(emojiButton(wrapper).attributes('aria-expanded')).toBe('true')

      await emojiButton(wrapper).trigger('click')
      expect(picker(wrapper).exists()).toBe(false)
    })

    it('inserts the picked emoji where the caret was, and keeps the picker open', async () => {
      const wrapper = mountBar()
      await typeAt(wrapper, 'hello world', 5)
      await emojiButton(wrapper).trigger('click')
      await flushPromises()

      await wrapper.find('.emoji-option').trigger('click')
      await flushPromises()

      expect(inputValue(wrapper)).toBe('hello😀 world')
      expect(input(wrapper).find('img.emoji-image').attributes('alt')).toBe('😀')
      expect(picker(wrapper).exists()).toBe(true)
      // The focus is back in the editor, with the caret after the emoji
      expect(document.activeElement).toBe(input(wrapper).element)
      expect(editorCaret(input(wrapper).element)).toBe(7)

      // A second emoji goes after the first one
      await wrapper.findAll('.emoji-option')[1]!.trigger('click')
      await flushPromises()
      expect(inputValue(wrapper)).toMatch(/^hello😀\p{Extended_Pictographic} world$/u)
      expect(editorCaret(input(wrapper).element)).toBe(inputValue(wrapper).indexOf(' world'))

      // Escape in the editor closes the picker
      await input(wrapper).trigger('keydown', { key: 'Escape' })
      expect(picker(wrapper).exists()).toBe(false)
    })

    it('sends a message with emojis as they are', async () => {
      await openConversation('conv-1')
      mockSend()
      const wrapper = mountBar()

      await write(wrapper, 'hi 👋 👨‍👩‍👧')
      await pressEnter(wrapper)

      expect(ws.sendMessage).toHaveBeenCalledExactlyOnceWith('conv-1', {
        content: 'hi 👋 👨‍👩‍👧',
        attachments: [],
      })
    })

    it('closes the picker with Escape and gives the focus back to the input', async () => {
      const wrapper = mountBar()
      await emojiButton(wrapper).trigger('click')
      await flushPromises()

      await wrapper.find('#emoji-search').trigger('keydown', { key: 'Escape' })

      expect(picker(wrapper).exists()).toBe(false)
      expect(document.activeElement).toBe(input(wrapper).element)
    })

    it('closes the picker on a click outside the message bar', async () => {
      const wrapper = mountBar()
      await emojiButton(wrapper).trigger('click')
      await flushPromises()

      document.body.dispatchEvent(new MouseEvent('mousedown', { bubbles: true }))
      await flushPromises()

      expect(picker(wrapper).exists()).toBe(false)
    })

    it('suggests emojis while a :shortcode is written', async () => {
      const wrapper = mountBar()

      await typeAt(wrapper, 'nice :thu')

      expect(suggestions(wrapper).map((x) => x.text())).toEqual([':thumbs_up:'])
      expect(suggestions(wrapper)[0]!.find('img').attributes('alt')).toBe('👍')
    })

    it('Enter picks the suggestion and does not send the message', async () => {
      await openConversation()
      const wrapper = mountBar()
      await typeAt(wrapper, 'nice :thu')

      await pressEnter(wrapper)

      expect(ws.sendMessage).not.toHaveBeenCalled()
      expect(inputValue(wrapper)).toBe('nice 👍')
      expect(suggestions(wrapper)).toHaveLength(0)
    })

    it('Enter sends the message once the suggestions are closed', async () => {
      await openConversation('conv-1')
      mockSend()
      const wrapper = mountBar()
      await typeAt(wrapper, 'nice :thu')
      await input(wrapper).trigger('keydown', { key: 'Escape' })

      await pressEnter(wrapper)

      expect(ws.sendMessage).toHaveBeenCalledExactlyOnceWith('conv-1', {
        content: 'nice :thu',
        attachments: [],
      })
    })

    it('a click on a suggestion picks it', async () => {
      const wrapper = mountBar()
      await typeAt(wrapper, ':dog')

      await suggestions(wrapper)[0]!.trigger('mousedown')
      await flushPromises()

      expect(inputValue(wrapper)).toBe('🐶')
    })

    it('turns a complete :shortcode: into its emoji', async () => {
      const wrapper = mountBar()

      await typeAt(wrapper, 'good :dog_face:')
      await flushPromises()

      expect(inputValue(wrapper)).toBe('good 🐶')
    })

    it('does not send while an IME is composing a character', async () => {
      await openConversation()
      const wrapper = mountBar()
      await write(wrapper, 'こんにちは')

      await input(wrapper).trigger('keydown', { key: 'Enter', isComposing: true })
      await flushPromises()

      expect(ws.sendMessage).not.toHaveBeenCalled()
    })
  })

  describe('custom emojis of the server', () => {
    const OWL = serverEmoji('0193a3c4-5b6e-7c8d-9e0f-1a2b3c4d5e6f', 'owl')
    // Same name as a Unicode emoji: the custom one wins
    const GRIN = serverEmoji('0193a3c4-5b6e-7c8d-9e0f-aaaaaaaaaaaa', 'grinning_face')
    const emojiButton = (wrapper: VueWrapper) =>
      wrapper.find<HTMLButtonElement>('button[aria-label="Emojis"]')
    const suggestions = (wrapper: VueWrapper) =>
      wrapper.findAll('#emoji-suggestions [role="option"]')

    async function typeAt(wrapper: VueWrapper, text: string) {
      typeInEditor(input(wrapper).element, text)
      await flushPromises()
    }

    // The open conversation is the channel "general" of the server s1
    async function openChannel() {
      const serverInfo = serverInfoStore()
      serverInfo.currentServer = { id: 's1', name: 'Owls' } as never
      serverInfo.currentChatChannel = {
        id: 'ch1',
        name: 'general',
        serverId: 's1',
        chatConversationId: 'conv-1',
      } as never
      await openConversation('conv-1')
    }

    beforeEach(() => {
      localStorage.clear()
      emojiMocks.getEmojiGroups.mockResolvedValue(emojiGroups())
      serverEmojiMocks.getServerEmojis.mockResolvedValue([OWL, GRIN])
    })

    it('loads the emojis of the server of the channel', async () => {
      await openChannel()
      mountBar()
      await flushPromises()

      expect(serverEmojiMocks.getServerEmojis).toHaveBeenCalledWith('s1')
    })

    it('sends ":name:" of an emoji of the server as <:name:id> and empties the input', async () => {
      await openChannel()
      mockSend()
      const wrapper = mountBar()
      await flushPromises()

      await write(wrapper, 'hi :owl: and :cat:')
      await pressEnter(wrapper)

      expect(ws.sendMessage).toHaveBeenCalledExactlyOnceWith('conv-1', {
        content: `hi <:owl:${OWL.id}> and :cat:`,
        attachments: [],
      })
      expect(inputValue(wrapper)).toBe('')
    })

    it('a message that fails goes back to the input as it was written', async () => {
      await openChannel()
      const ack = mockSend()
      const wrapper = mountBar()
      await flushPromises()

      await write(wrapper, 'hi :owl:')
      await pressEnter(wrapper)
      ack.reject(new Error('timeout'))
      await flushPromises()

      // The emoji was already an image in the editor, and comes back as one
      expect(inputValue(wrapper)).toBe(`hi <:owl:${OWL.id}>`)
      expect(input(wrapper).find('img.custom-emoji').attributes('alt')).toBe(':owl:')
    })

    it('in a direct conversation ":name:" is sent as text and no emojis are loaded', async () => {
      await openConversation('dm-1')
      mockSend()
      const wrapper = mountBar()
      await flushPromises()

      await write(wrapper, 'hi :owl:')
      await pressEnter(wrapper)

      expect(serverEmojiMocks.getServerEmojis).not.toHaveBeenCalled()
      expect(ws.sendMessage).toHaveBeenCalledExactlyOnceWith('dm-1', {
        content: 'hi :owl:',
        attachments: [],
      })
    })

    it('the picker has a tab with the emojis of the server, and picking one writes its image', async () => {
      await openChannel()
      const wrapper = mountBar()
      await flushPromises()

      await emojiButton(wrapper).trigger('click')
      await flushPromises()

      const tab = wrapper.find('.server-emoji-tab')
      expect(tab.attributes('aria-label')).toBe('Owls')
      expect(tab.attributes('aria-selected')).toBe('true')
      const options = wrapper.findAll('.custom-emoji-option')
      expect(options.map((x) => x.find('img').attributes('alt'))).toEqual([
        ':owl:',
        ':grinning_face:',
      ])

      await options[0]!.trigger('click')
      expect(inputValue(wrapper)).toBe(`<:owl:${OWL.id}>`)
      expect(input(wrapper).find('img.custom-emoji').attributes('src')).toBe(OWL.url)
      // Custom emojis are not saved as recent: they belong to one server
      expect(localStorage.getItem('hootout.recentEmojis')).toBeNull()
    })

    it('suggests the emojis of the server first while ":name" is written', async () => {
      await openChannel()
      const wrapper = mountBar()
      await flushPromises()

      await typeAt(wrapper, 'hi :gri')

      const texts = suggestions(wrapper).map((x) => x.text())
      expect(texts[0]).toBe(':grinning_face:')
      expect(suggestions(wrapper)[0]!.classes()).toContain('custom-emoji-suggestion')
      expect(texts.slice(1)).toContain(':grinning_face:')
    })

    it('choosing a suggested emoji of the server writes its image', async () => {
      await openChannel()
      const wrapper = mountBar()
      await flushPromises()

      await typeAt(wrapper, 'hi :ow')
      await input(wrapper).trigger('keydown', { key: 'Enter' })
      await flushPromises()

      expect(inputValue(wrapper)).toBe(`hi <:owl:${OWL.id}>`)
      expect(input(wrapper).find('img.custom-emoji').attributes('alt')).toBe(':owl:')
      expect(ws.sendMessage).not.toHaveBeenCalled()
    })

    it('a complete ":name:" of an emoji of the server becomes its image, even if a Unicode emoji has that name', async () => {
      await openChannel()
      const wrapper = mountBar()
      await flushPromises()

      await typeAt(wrapper, 'hi :grinning_face:')

      expect(inputValue(wrapper)).toBe(`hi <:grinning_face:${GRIN.id}>`)
      expect(input(wrapper).findAll('img')).toHaveLength(1)
      expect(suggestions(wrapper)).toHaveLength(0)
    })

    it('without the emojis of the server (the request failed) the message is sent as text', async () => {
      serverEmojiMocks.getServerEmojis.mockRejectedValue(new Error('500'))
      await openChannel()
      mockSend()
      const wrapper = mountBar()
      await flushPromises()

      await write(wrapper, 'hi :owl:')
      await pressEnter(wrapper)

      expect(ws.sendMessage).toHaveBeenCalledExactlyOnceWith('conv-1', {
        content: 'hi :owl:',
        attachments: [],
      })
    })
  })

  describe('stickers of the server', () => {
    const OWL = serverSticker('st-owl', 'Happy owl')
    const PARTY = serverSticker('st-party', 'Party')
    const stickerButton = (wrapper: VueWrapper) =>
      wrapper.find<HTMLButtonElement>('button[aria-label="Stickers"]')
    const emojiButton = (wrapper: VueWrapper) =>
      wrapper.find<HTMLButtonElement>('button[aria-label="Emojis"]')
    const stickerPicker = (wrapper: VueWrapper) => wrapper.find('#sticker-picker')
    const stickerOption = (wrapper: VueWrapper, name: string) =>
      wrapper.find<HTMLButtonElement>(`button[aria-label="Send ${name}"]`)

    // The open conversation is the channel "general" of the server s1
    async function openChannel() {
      const serverInfo = serverInfoStore()
      serverInfo.currentServer = { id: 's1', name: 'Owls' } as never
      serverInfo.currentChatChannel = {
        id: 'ch1',
        name: 'general',
        serverId: 's1',
        chatConversationId: 'conv-1',
      } as never
      await openConversation('conv-1')
    }

    async function openPicker(wrapper: VueWrapper) {
      await stickerButton(wrapper).trigger('click')
      await flushPromises()
    }

    beforeEach(() => {
      serverEmojiMocks.getServerEmojis.mockResolvedValue([])
      serverStickerMocks.getServerStickers.mockResolvedValue([OWL, PARTY])
    })

    it('has no stickers button in a direct conversation', async () => {
      await openConversation('dm-1')
      const wrapper = mountBar()
      await flushPromises()

      expect(stickerButton(wrapper).exists()).toBe(false)
      expect(serverStickerMocks.getServerStickers).not.toHaveBeenCalled()
    })

    it('loads the stickers of the server of the channel and shows them in the picker', async () => {
      await openChannel()
      const wrapper = mountBar()
      await flushPromises()
      expect(serverStickerMocks.getServerStickers).toHaveBeenCalledWith('s1')
      expect(stickerButton(wrapper).attributes('aria-expanded')).toBe('false')

      await openPicker(wrapper)

      expect(stickerButton(wrapper).attributes('aria-expanded')).toBe('true')
      expect(stickerPicker(wrapper).text()).toContain('Owls stickers')
      const images = stickerPicker(wrapper).findAll('img')
      expect(images.map((x) => x.attributes('alt'))).toEqual(['Happy owl', 'Party'])
      expect(images[0]!.attributes('src')).toBe(OWL.url)
      expect(images[0]!.attributes('width')).toBe('96')
    })

    it('a click on a sticker sends it alone, closes the picker and keeps the text', async () => {
      await openChannel()
      mockSend('ack-1')
      const wrapper = mountBar()
      await flushPromises()
      await write(wrapper, 'not sent yet')

      await openPicker(wrapper)
      await stickerOption(wrapper, 'Happy owl').trigger('click')
      await flushPromises()

      expect(ws.sendMessage).toHaveBeenCalledExactlyOnceWith('conv-1', {
        type: ChatMessageType.Sticker,
        stickerId: OWL.id,
        content: '',
        attachments: [],
      })
      expect(stickerPicker(wrapper).exists()).toBe(false)
      expect(inputValue(wrapper)).toBe('not sent yet')
      expect(document.activeElement).toBe(input(wrapper).element)
      // Pending with the sticker, so it can be drawn before the ack
      const pending = conversationStore().pendingMessages['conv-1']!['ack-1']!
      expect(pending.type).toBe(ChatMessageType.Sticker)
      expect(pending.sticker).toEqual({ id: OWL.id, name: OWL.name, url: OWL.url })
    })

    it('the pending sticker goes away when the ack arrives or when it fails', async () => {
      await openChannel()
      const first = mockSend('ack-1')
      const second = mockSend('ack-2')
      const wrapper = mountBar()
      await flushPromises()

      await openPicker(wrapper)
      await stickerOption(wrapper, 'Happy owl').trigger('click')
      await openPicker(wrapper)
      await stickerOption(wrapper, 'Party').trigger('click')
      await flushPromises()

      first.resolve(ackFor('ack-1', { id: 'saved-1', content: '', type: ChatMessageType.Sticker }))
      second.reject(new Error('timeout'))
      await flushPromises()

      const store = conversationStore()
      expect(store.pendingMessages['conv-1'] ?? {}).toEqual({})
      expect(store.currentMessages.map((x) => x.id)).toEqual(['saved-1'])
      expect(inputValue(wrapper)).toBe('')
    })

    it('only one picker is open at a time', async () => {
      await openChannel()
      emojiMocks.getEmojiGroups.mockResolvedValue(emojiGroups())
      const wrapper = mountBar()
      await flushPromises()

      await openPicker(wrapper)
      await emojiButton(wrapper).trigger('click')
      await flushPromises()
      expect(stickerPicker(wrapper).exists()).toBe(false)
      expect(wrapper.find('#emoji-picker').exists()).toBe(true)

      await openPicker(wrapper)
      expect(stickerPicker(wrapper).exists()).toBe(true)
      expect(wrapper.find('#emoji-picker').exists()).toBe(false)
    })

    it('Escape closes the picker and gives the focus back to the editor', async () => {
      await openChannel()
      const wrapper = mountBar()
      await flushPromises()

      await openPicker(wrapper)
      await stickerPicker(wrapper).trigger('keydown', { key: 'Escape' })

      expect(stickerPicker(wrapper).exists()).toBe(false)
      expect(document.activeElement).toBe(input(wrapper).element)
    })

    it('a click outside the bar closes the picker', async () => {
      await openChannel()
      const wrapper = mountBar()
      await flushPromises()
      await openPicker(wrapper)

      document.body.dispatchEvent(new MouseEvent('mousedown', { bubbles: true }))
      await flushPromises()

      expect(stickerPicker(wrapper).exists()).toBe(false)
    })

    it('says so when the server has no stickers', async () => {
      serverStickerMocks.getServerStickers.mockResolvedValue([])
      await openChannel()
      const wrapper = mountBar()
      await flushPromises()

      await openPicker(wrapper)

      expect(stickerPicker(wrapper).find('#no-stickers-to-send').text()).toBe(
        'This server has no stickers yet.'
      )
    })
  })
})
