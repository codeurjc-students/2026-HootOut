import { describe, it, expect, vi, beforeEach } from 'vitest'
import { mount, flushPromises, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import { defineComponent, h } from 'vue'
import ServerStickers from '@/components/server/settings/stickers/ServerStickers.vue'
import { serverInfoStore } from '@/stores/serverInfo'
import { ApiError, ServerPermissionType, type ChatServer } from '@/types'
import { setPermissions } from '@/test-utils/permissions'
import { serverSticker } from '@/test-utils/serverStickers'
import { MAX_SERVER_STICKERS } from '@/services/serverSticker/serverStickerRules'

// ---------- mocks ----------

const mocks = vi.hoisted(() => ({
  stickerService: {
    getServerStickers: vi.fn(),
    createServerSticker: vi.fn(),
    updateServerSticker: vi.fn(),
    deleteServerSticker: vi.fn(),
  },
  mediaFileService: { uploadFile: vi.fn() },
}))
vi.mock('@/services/serverSticker/ServerStickerService', () => ({ default: mocks.stickerService }))
vi.mock('@/services/mediaFile/MediaFileService', () => ({ default: mocks.mediaFileService }))

const { stickerService, mediaFileService } = mocks

// ---------- helpers ----------

const server = { id: 's1', name: 'My Server' } as ChatServer

async function mountStickers(): Promise<VueWrapper> {
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/', name: 'serverSettings', component: defineComponent({ render: () => h('p') }) },
    ],
  })
  await router.push('/')
  const wrapper = mount(ServerStickers, {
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
  wrapper.findAll('button').find((b) => b.text().startsWith('Upload Sticker:'))
const modal = (wrapper: VueWrapper, title: string) =>
  wrapper.findAll('.modal').find((m) => m.find('h2').text() === title)

function stickers(count: number) {
  return Array.from({ length: count }, (_, i) => serverSticker(`e${i}`, `sticker_${i}`))
}

async function selectFile(wrapper: Pick<VueWrapper, 'find'>, file: File) {
  const input = wrapper.find('#file-input')
  const files = { 0: file, length: 1, item: (i: number) => (i === 0 ? file : null) }
  Object.defineProperty(input.element, 'files', { value: files, configurable: true })
  await input.trigger('change')
  await flushPromises()
}

// ---------- tests ----------

describe('ServerStickers.vue', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    setActivePinia(createPinia())
    serverInfoStore().currentServer = server
    setPermissions(ServerPermissionType.ManageStickers)
    stickerService.getServerStickers.mockResolvedValue([])
  })

  describe('table', () => {
    it('shows each sticker with its image and its name', async () => {
      stickerService.getServerStickers.mockResolvedValue([
        serverSticker('e1', 'owl'),
        serverSticker('e2', 'party'),
      ])

      const wrapper = await mountStickers()

      expect(stickerService.getServerStickers).toHaveBeenCalledWith('s1')
      expect(names(wrapper)).toEqual(['owl', 'party'])
      const img = rows(wrapper)[0]!.find('img.server-sticker-image')
      expect(img.attributes('src')).toBe('https://media.test/e1.png')
      expect(img.attributes('alt')).toBe('owl')
      expect(wrapper.find('#sticker-count').text()).toBe(`2 / ${MAX_SERVER_STICKERS}`)
      expect(wrapper.find('#no-stickers').exists()).toBe(false)
    })

    it('says when the server has no stickers', async () => {
      const wrapper = await mountStickers()

      expect(wrapper.find('#no-stickers').text()).toContain('no custom stickers')
      expect(rows(wrapper)).toHaveLength(0)
      expect(wrapper.find('#sticker-count').text()).toBe(`0 / ${MAX_SERVER_STICKERS}`)
    })

    it('shows 10 stickers per page, and the rest in the next pages', async () => {
      stickerService.getServerStickers.mockResolvedValue(stickers(25))
      const wrapper = await mountStickers()

      expect(names(wrapper)).toEqual(stickers(10).map((x) => x.name))
      expect(wrapper.text()).toContain('Page 1 / 3')

      await wrapper.find('button.inline-btn:not([disabled])').trigger('click')
      await flushPromises()
      expect(names(wrapper)).toEqual(
        stickers(20)
          .slice(10)
          .map((x) => x.name)
      )
      expect(wrapper.text()).toContain('Page 2 / 3')

      const next = wrapper.findAll('button.inline-btn').filter((b) => b.text() === 'chevron_right')
      await next[0]!.trigger('click')
      await flushPromises()
      expect(names(wrapper)).toEqual(
        stickers(25)
          .slice(20)
          .map((x) => x.name)
      )
      expect(wrapper.text()).toContain('Page 3 / 3')
    })

    it('always asks the API again when the page is opened', async () => {
      await mountStickers()
      await mountStickers()

      expect(stickerService.getServerStickers).toHaveBeenCalledTimes(2)
    })

    it('shows an error if the stickers cannot be loaded', async () => {
      stickerService.getServerStickers.mockRejectedValue(new ApiError(500, 'boom'))

      const wrapper = await mountStickers()

      expect(wrapper.find('[role="alert"]').text()).toBe('Something went wrong. Please try again.')
    })
  })

  describe('permissions', () => {
    it('without ManageStickers only shows the stickers: no upload, edit or delete', async () => {
      setPermissions(ServerPermissionType.SendMessages)
      stickerService.getServerStickers.mockResolvedValue([serverSticker('e1', 'owl')])

      const wrapper = await mountStickers()

      expect(names(wrapper)).toEqual(['owl'])
      expect(uploadButton(wrapper)).toBeUndefined()
      expect(button(wrapper, 'Edit owl').exists()).toBe(false)
      expect(button(wrapper, 'Delete owl').exists()).toBe(false)
    })

    it('hides the upload button when the server has the maximum of stickers', async () => {
      stickerService.getServerStickers.mockResolvedValue(stickers(MAX_SERVER_STICKERS))

      const wrapper = await mountStickers()

      expect(uploadButton(wrapper)).toBeUndefined()
      expect(button(wrapper, 'Edit sticker_0').exists()).toBe(true)
    })
  })

  describe('delete', () => {
    it('deletes the sticker and draws the table again without it', async () => {
      stickerService.getServerStickers.mockResolvedValueOnce([
        serverSticker('e1', 'owl'),
        serverSticker('e2', 'party'),
      ])
      stickerService.getServerStickers.mockResolvedValue([serverSticker('e2', 'party')])
      stickerService.deleteServerSticker.mockResolvedValue(undefined)
      const wrapper = await mountStickers()

      await button(wrapper, 'Delete owl').trigger('click')
      await flushPromises()

      expect(stickerService.deleteServerSticker).toHaveBeenCalledWith('s1', 'e1')
      expect(names(wrapper)).toEqual(['party'])
      expect(wrapper.find('#sticker-count').text()).toBe(`1 / ${MAX_SERVER_STICKERS}`)
    })

    it('shows the error of a delete that fails and keeps the sticker', async () => {
      stickerService.getServerStickers.mockResolvedValue([serverSticker('e1', 'owl')])
      stickerService.deleteServerSticker.mockRejectedValue(new ApiError(403, 'Forbidden'))
      const wrapper = await mountStickers()

      await button(wrapper, 'Delete owl').trigger('click')
      await flushPromises()

      expect(wrapper.find('[role="alert"]').text()).toBe('You need the Manage Stickers permission.')
      expect(names(wrapper)).toEqual(['owl'])
    })
  })

  describe('edit', () => {
    it('opens the modal with the sticker, renames it and shows the new name in the table', async () => {
      stickerService.getServerStickers.mockResolvedValue([
        serverSticker('e1', 'owl'),
        serverSticker('e2', 'party'),
      ])
      stickerService.updateServerSticker.mockResolvedValue(serverSticker('e1', 'big_owl'))
      const wrapper = await mountStickers()
      expect(modal(wrapper, 'Edit Sticker')).toBeUndefined()

      await button(wrapper, 'Edit owl').trigger('click')
      const edit = modal(wrapper, 'Edit Sticker')!
      const input = edit.find<HTMLInputElement>('#update-sticker-name')
      expect(input.element.value).toBe('owl')
      expect(edit.find('img').attributes('src')).toBe('https://media.test/e1.png')

      await input.setValue('big_owl')
      await edit.find('form').trigger('submit')
      await flushPromises()

      expect(stickerService.updateServerSticker).toHaveBeenCalledWith(
        { name: 'big_owl' },
        's1',
        'e1'
      )
      expect(modal(wrapper, 'Edit Sticker')).toBeUndefined()
      expect(names(wrapper)).toEqual(['big_owl', 'party'])
      expect(rows(wrapper)[0]!.find('img').attributes('alt')).toBe('big_owl')
    })
  })

  describe('upload', () => {
    it('uploads a sticker from the modal and adds it to the table', async () => {
      stickerService.getServerStickers.mockResolvedValueOnce([])
      stickerService.getServerStickers.mockResolvedValue([serverSticker('e1', 'owl')])
      mediaFileService.uploadFile.mockResolvedValue({
        id: 'file-1',
        contentType: 'image/png',
        fileName: 'owl.png',
        bytesSize: 1000,
        url: 'https://media.test/file-1.png',
      })
      stickerService.createServerSticker.mockResolvedValue(serverSticker('e1', 'owl'))
      const wrapper = await mountStickers()

      await uploadButton(wrapper)!.trigger('click')
      const upload = modal(wrapper, 'Upload Sticker')!
      await selectFile(upload, new File(['x'], 'owl.png', { type: 'image/png' }))
      await upload.find('form').trigger('submit')
      await flushPromises()

      expect(stickerService.createServerSticker).toHaveBeenCalledWith(
        { name: 'owl', mediaFileId: 'file-1' },
        's1'
      )
      expect(modal(wrapper, 'Upload Sticker')).toBeUndefined()
      expect(names(wrapper)).toEqual(['owl'])
      expect(wrapper.find('#sticker-count').text()).toBe(`1 / ${MAX_SERVER_STICKERS}`)
    })
  })
})
