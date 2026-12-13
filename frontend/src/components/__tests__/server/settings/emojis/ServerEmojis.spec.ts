import { describe, it, expect, vi, beforeEach } from 'vitest'
import { mount, flushPromises, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import { defineComponent, h } from 'vue'
import ServerEmojis from '@/components/server/settings/emojis/ServerEmojis.vue'
import { serverInfoStore } from '@/stores/serverInfo'
import { ApiError, ServerPermissionType, type ChatServer } from '@/types'
import { setPermissions } from '@/test-utils/permissions'
import { serverEmoji } from '@/test-utils/serverEmojis'
import { MAX_SERVER_EMOJIS } from '@/services/serverEmoji/serverEmojiRules'

// ---------- mocks ----------

const mocks = vi.hoisted(() => ({
  emojiService: {
    getServerEmojis: vi.fn(),
    createServerEmoji: vi.fn(),
    updateServerEmoji: vi.fn(),
    deleteServerEmoji: vi.fn(),
  },
  mediaFileService: { uploadFile: vi.fn() },
}))
vi.mock('@/services/serverEmoji/ServerEmojiService', () => ({ default: mocks.emojiService }))
vi.mock('@/services/mediaFile/MediaFileService', () => ({ default: mocks.mediaFileService }))

const { emojiService, mediaFileService } = mocks

// ---------- helpers ----------

const server = { id: 's1', name: 'My Server' } as ChatServer

async function mountEmojis(): Promise<VueWrapper> {
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/', name: 'serverSettings', component: defineComponent({ render: () => h('p') }) },
    ],
  })
  await router.push('/')
  const wrapper = mount(ServerEmojis, {
    global: {
      plugins: [router],
      // The modals are teleported to the body: here they stay inside the component
      stubs: { teleport: true },
      directives: { tooltip: {} },
    },
  })
  await flushPromises()
  return wrapper
}

const rows = (wrapper: VueWrapper) => wrapper.findAll('tbody tr')
// The second column has the name
const names = (wrapper: VueWrapper) => rows(wrapper).map((r) => r.findAll('td')[1]!.text())
const button = (wrapper: VueWrapper, label: string) =>
  wrapper.find<HTMLButtonElement>(`button[aria-label="${label}"]`)
const uploadButton = (wrapper: VueWrapper) =>
  wrapper.findAll('button').find((b) => b.text().startsWith('Upload Emoji:'))
const modal = (wrapper: VueWrapper, title: string) =>
  wrapper.findAll('.modal').find((m) => m.find('h2').text() === title)

function emojis(count: number) {
  return Array.from({ length: count }, (_, i) => serverEmoji(`e${i}`, `emoji_${i}`))
}

async function selectFile(wrapper: Pick<VueWrapper, 'find'>, file: File) {
  const input = wrapper.find('#file-input')
  const files = { 0: file, length: 1, item: (i: number) => (i === 0 ? file : null) }
  Object.defineProperty(input.element, 'files', { value: files, configurable: true })
  await input.trigger('change')
  await flushPromises()
}

// ---------- tests ----------

describe('ServerEmojis.vue', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    setActivePinia(createPinia())
    serverInfoStore().currentServer = server
    setPermissions(ServerPermissionType.ManageEmojis)
    emojiService.getServerEmojis.mockResolvedValue([])
  })

  describe('table', () => {
    it('shows each emoji with its image and its name', async () => {
      emojiService.getServerEmojis.mockResolvedValue([
        serverEmoji('e1', 'owl'),
        serverEmoji('e2', 'party'),
      ])

      const wrapper = await mountEmojis()

      expect(emojiService.getServerEmojis).toHaveBeenCalledWith('s1')
      expect(names(wrapper)).toEqual(['owl', 'party'])
      const img = rows(wrapper)[0]!.find('img.server-emoji-image')
      expect(img.attributes('src')).toBe('https://media.test/e1.png')
      expect(img.attributes('alt')).toBe(':owl:')
      expect(wrapper.find('#emoji-count').text()).toBe(`2 / ${MAX_SERVER_EMOJIS}`)
      expect(wrapper.find('#no-emojis').exists()).toBe(false)
    })

    it('says when the server has no emojis', async () => {
      const wrapper = await mountEmojis()

      expect(wrapper.find('#no-emojis').text()).toContain('no custom emojis')
      expect(rows(wrapper)).toHaveLength(0)
      expect(wrapper.find('#emoji-count').text()).toBe(`0 / ${MAX_SERVER_EMOJIS}`)
    })

    it('shows 10 emojis per page, and the rest in the next pages', async () => {
      emojiService.getServerEmojis.mockResolvedValue(emojis(25))
      const wrapper = await mountEmojis()

      expect(names(wrapper)).toEqual(emojis(10).map((x) => x.name))
      expect(wrapper.text()).toContain('Page 1 / 3')

      await wrapper.find('button.inline-btn:not([disabled])').trigger('click')
      await flushPromises()
      expect(names(wrapper)).toEqual(
        emojis(20)
          .slice(10)
          .map((x) => x.name)
      )
      expect(wrapper.text()).toContain('Page 2 / 3')

      const next = wrapper.findAll('button.inline-btn').filter((b) => b.text() === 'chevron_right')
      await next[0]!.trigger('click')
      await flushPromises()
      expect(names(wrapper)).toEqual(
        emojis(25)
          .slice(20)
          .map((x) => x.name)
      )
      expect(wrapper.text()).toContain('Page 3 / 3')
    })

    it('always asks the API again when the page is opened', async () => {
      await mountEmojis()
      await mountEmojis()

      expect(emojiService.getServerEmojis).toHaveBeenCalledTimes(2)
    })

    it('shows an error if the emojis cannot be loaded', async () => {
      emojiService.getServerEmojis.mockRejectedValue(new ApiError(500, 'boom'))

      const wrapper = await mountEmojis()

      expect(wrapper.find('[role="alert"]').text()).toBe('Something went wrong. Please try again.')
    })
  })

  describe('permissions', () => {
    it('without ManageEmojis only shows the emojis: no upload, edit or delete', async () => {
      setPermissions(ServerPermissionType.SendMessages)
      emojiService.getServerEmojis.mockResolvedValue([serverEmoji('e1', 'owl')])

      const wrapper = await mountEmojis()

      expect(names(wrapper)).toEqual(['owl'])
      expect(uploadButton(wrapper)).toBeUndefined()
      expect(button(wrapper, 'Edit owl').exists()).toBe(false)
      expect(button(wrapper, 'Delete owl').exists()).toBe(false)
    })

    it('hides the upload button when the server has the maximum of emojis', async () => {
      emojiService.getServerEmojis.mockResolvedValue(emojis(MAX_SERVER_EMOJIS))

      const wrapper = await mountEmojis()

      expect(uploadButton(wrapper)).toBeUndefined()
      expect(button(wrapper, 'Edit emoji_0').exists()).toBe(true)
    })
  })

  describe('delete', () => {
    it('deletes the emoji and draws the table again without it', async () => {
      emojiService.getServerEmojis.mockResolvedValueOnce([
        serverEmoji('e1', 'owl'),
        serverEmoji('e2', 'party'),
      ])
      emojiService.getServerEmojis.mockResolvedValue([serverEmoji('e2', 'party')])
      emojiService.deleteServerEmoji.mockResolvedValue(undefined)
      const wrapper = await mountEmojis()

      await button(wrapper, 'Delete owl').trigger('click')
      await flushPromises()

      expect(emojiService.deleteServerEmoji).toHaveBeenCalledWith('s1', 'e1')
      expect(names(wrapper)).toEqual(['party'])
      expect(wrapper.find('#emoji-count').text()).toBe(`1 / ${MAX_SERVER_EMOJIS}`)
    })

    it('shows the error of a delete that fails and keeps the emoji', async () => {
      emojiService.getServerEmojis.mockResolvedValue([serverEmoji('e1', 'owl')])
      emojiService.deleteServerEmoji.mockRejectedValue(new ApiError(403, 'Forbidden'))
      const wrapper = await mountEmojis()

      await button(wrapper, 'Delete owl').trigger('click')
      await flushPromises()

      expect(wrapper.find('[role="alert"]').text()).toBe('You need the Manage Emojis permission.')
      expect(names(wrapper)).toEqual(['owl'])
    })
  })

  describe('edit', () => {
    it('opens the modal with the emoji, renames it and shows the new name in the table', async () => {
      emojiService.getServerEmojis.mockResolvedValue([
        serverEmoji('e1', 'owl'),
        serverEmoji('e2', 'party'),
      ])
      emojiService.updateServerEmoji.mockResolvedValue(serverEmoji('e1', 'big_owl'))
      const wrapper = await mountEmojis()
      expect(modal(wrapper, 'Edit Emoji')).toBeUndefined()

      await button(wrapper, 'Edit owl').trigger('click')
      const edit = modal(wrapper, 'Edit Emoji')!
      const input = edit.find<HTMLInputElement>('#update-emoji-name')
      expect(input.element.value).toBe('owl')
      expect(edit.find('img').attributes('src')).toBe('https://media.test/e1.png')

      await input.setValue('big_owl')
      await edit.find('form').trigger('submit')
      await flushPromises()

      expect(emojiService.updateServerEmoji).toHaveBeenCalledWith({ name: 'big_owl' }, 's1', 'e1')
      expect(modal(wrapper, 'Edit Emoji')).toBeUndefined()
      expect(names(wrapper)).toEqual(['big_owl', 'party'])
      expect(rows(wrapper)[0]!.find('img').attributes('alt')).toBe(':big_owl:')
    })
  })

  describe('upload', () => {
    it('uploads an emoji from the modal and adds it to the table', async () => {
      emojiService.getServerEmojis.mockResolvedValueOnce([])
      emojiService.getServerEmojis.mockResolvedValue([serverEmoji('e1', 'owl')])
      mediaFileService.uploadFile.mockResolvedValue({
        id: 'file-1',
        contentType: 'image/png',
        fileName: 'owl.png',
        bytesSize: 1000,
        url: 'https://media.test/file-1.png',
      })
      emojiService.createServerEmoji.mockResolvedValue(serverEmoji('e1', 'owl'))
      const wrapper = await mountEmojis()

      await uploadButton(wrapper)!.trigger('click')
      const upload = modal(wrapper, 'Upload Emoji')!
      await selectFile(upload, new File(['x'], 'owl.png', { type: 'image/png' }))
      await upload.find('form').trigger('submit')
      await flushPromises()

      expect(emojiService.createServerEmoji).toHaveBeenCalledWith(
        { name: 'owl', mediaFileId: 'file-1' },
        's1'
      )
      expect(modal(wrapper, 'Upload Emoji')).toBeUndefined()
      expect(names(wrapper)).toEqual(['owl'])
      expect(wrapper.find('#emoji-count').text()).toBe(`1 / ${MAX_SERVER_EMOJIS}`)
    })
  })
})
