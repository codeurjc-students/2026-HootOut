import { describe, it, expect, vi, beforeEach } from 'vitest'
import { mount, flushPromises, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import CreateServerStickerForm from '@/components/server/settings/stickers/CreateServerStickerForm.vue'
import { serverStickersStore } from '@/stores/serverStickers'
import { ApiError, ValidationError, type ChatServer } from '@/types'
import { serverSticker } from '@/test-utils/serverStickers'
import { STICKER_FILE_ACCEPT, MAX_STICKER_BYTES } from '@/services/serverSticker/serverStickerRules'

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

const server = { id: 's1', name: 'My Server' } as ChatServer

function mountForm(): VueWrapper {
  return mount(CreateServerStickerForm, { props: { server } })
}

function imageFile(name: string, size = 1000, type = 'image/png'): File {
  const file = new File(['x'], name, { type })
  Object.defineProperty(file, 'size', { value: size })
  return file
}

async function selectFile(wrapper: VueWrapper, file: File) {
  const input = wrapper.find('#file-input')
  const files = { 0: file, length: 1, item: (i: number) => (i === 0 ? file : null) }
  Object.defineProperty(input.element, 'files', { value: files, configurable: true })
  await input.trigger('change')
  await flushPromises()
}

function uploadReturns(id = 'file-1') {
  mediaFileService.uploadFile.mockResolvedValue({
    id,
    contentType: 'image/png',
    fileName: `${id}.png`,
    bytesSize: 1000,
    url: `https://media.test/${id}.png`,
  })
}

const nameInput = (wrapper: VueWrapper) => wrapper.find<HTMLInputElement>('#create-sticker-name')
const submitButton = (wrapper: VueWrapper) =>
  wrapper.find<HTMLButtonElement>('button[type="submit"]')
const alert = (wrapper: VueWrapper) => wrapper.find('[role="alert"]')
const fieldErrors = (wrapper: VueWrapper) =>
  wrapper.findAll('.custom-form-error:not([role="alert"])').map((p) => p.text())

describe('CreateServerStickerForm.vue', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    setActivePinia(createPinia())
  })

  it('only accepts the image types of the stickers', () => {
    const wrapper = mountForm()

    expect(wrapper.find('#file-input').attributes('accept')).toBe(STICKER_FILE_ACCEPT)
  })

  it('cannot be sent without an image or without a name', async () => {
    uploadReturns()
    const wrapper = mountForm()
    expect(submitButton(wrapper).element.disabled).toBe(true)

    await nameInput(wrapper).setValue('owl')
    expect(submitButton(wrapper).element.disabled).toBe(true)

    await selectFile(wrapper, imageFile('owl.png'))
    expect(submitButton(wrapper).element.disabled).toBe(false)

    await nameInput(wrapper).setValue('  ')
    expect(submitButton(wrapper).element.disabled).toBe(true)
  })

  it('uploads the image, shows it and takes the name from the file', async () => {
    uploadReturns('file-1')
    const wrapper = mountForm()

    await selectFile(wrapper, imageFile('party owl.png'))

    expect(mediaFileService.uploadFile).toHaveBeenCalledTimes(1)
    expect(wrapper.find('img').attributes('src')).toBe('https://media.test/file-1.png')
    expect(nameInput(wrapper).element.value).toBe('party owl')
  })

  it('the name from the file can be the one of another sticker of the server', async () => {
    uploadReturns()
    serverStickersStore().byServer = {
      s1: { stickers: [serverSticker('e1', 'owl')], loadedAt: Date.now() },
    }
    const wrapper = mountForm()

    await selectFile(wrapper, imageFile('OWL.png'))

    expect(nameInput(wrapper).element.value).toBe('OWL')
  })

  it('keeps a name that was already typed', async () => {
    uploadReturns()
    const wrapper = mountForm()
    await nameInput(wrapper).setValue('my_name')

    await selectFile(wrapper, imageFile('owl.png'))

    expect(nameInput(wrapper).element.value).toBe('my_name')
  })

  it('creates the sticker with the name and the uploaded file and emits success', async () => {
    uploadReturns('file-1')
    const created = serverSticker('e1', 'owl')
    stickerService.createServerSticker.mockResolvedValue(created)
    const wrapper = mountForm()

    await selectFile(wrapper, imageFile('owl.png'))
    await wrapper.find('form').trigger('submit')
    await flushPromises()

    expect(stickerService.createServerSticker).toHaveBeenCalledWith(
      { name: 'owl', mediaFileId: 'file-1' },
      's1'
    )
    expect(wrapper.emitted('success')).toEqual([[created]])
    // The form is empty again: a second sticker does not reuse the image
    expect(nameInput(wrapper).element.value).toBe('')
    expect(wrapper.find('img').exists()).toBe(false)
    expect(submitButton(wrapper).element.disabled).toBe(true)
  })

  it.each([
    ['an image type that is not allowed', imageFile('icon.svg', 100, 'image/svg+xml'), 'PNG, GIF'],
    ['an image that is too big', imageFile('big.png', MAX_STICKER_BYTES + 1), 'KB'],
  ])('does not upload %s and says why', async (_, file, message) => {
    const wrapper = mountForm()

    await selectFile(wrapper, file)

    expect(mediaFileService.uploadFile).not.toHaveBeenCalled()
    expect(fieldErrors(wrapper).join(' ')).toContain(message)
    expect(submitButton(wrapper).element.disabled).toBe(true)
  })

  it('says when the upload fails', async () => {
    mediaFileService.uploadFile.mockRejectedValue(new ApiError(500, 'boom'))
    const wrapper = mountForm()
    await nameInput(wrapper).setValue('owl')

    await selectFile(wrapper, imageFile('owl.png'))

    expect(fieldErrors(wrapper)).toEqual(['Something went wrong. Please try again.'])
    expect(wrapper.find('img').exists()).toBe(false)
    expect(submitButton(wrapper).element.disabled).toBe(true)
  })

  it('shows the errors of the name below it for a validation error', async () => {
    uploadReturns()
    stickerService.createServerSticker.mockRejectedValue(
      new ValidationError(
        [
          {
            propertyName: 'Name',
            errorCode: 'Duplicated',
            errorMessage: 'The name must have between 2 and 30 characters',
          },
        ],
        400
      )
    )
    const wrapper = mountForm()

    await selectFile(wrapper, imageFile('owl.png'))
    await wrapper.find('form').trigger('submit')
    await flushPromises()

    expect(alert(wrapper).text()).toBe('Please review the form.')
    expect(fieldErrors(wrapper)).toEqual(['The name must have between 2 and 30 characters'])
    expect(wrapper.emitted('success')).toBeUndefined()
  })

  it('says when the user lost the permission', async () => {
    uploadReturns()
    stickerService.createServerSticker.mockRejectedValue(new ApiError(403, 'Forbidden'))
    const wrapper = mountForm()

    await selectFile(wrapper, imageFile('owl.png'))
    await wrapper.find('form').trigger('submit')
    await flushPromises()

    expect(alert(wrapper).text()).toBe('You need the Manage Stickers permission.')
  })
})
