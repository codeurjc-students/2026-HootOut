import { describe, it, expect, vi, beforeEach } from 'vitest'
import { mount, flushPromises, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import UpdateServerStickerForm from '@/components/server/settings/stickers/UpdateServerStickerForm.vue'
import { serverStickersStore } from '@/stores/serverStickers'
import { ApiError, ValidationError, type ChatServer, type ServerSticker } from '@/types'
import { serverSticker } from '@/test-utils/serverStickers'

const stickerService = vi.hoisted(() => ({
  getServerStickers: vi.fn(),
  createServerSticker: vi.fn(),
  updateServerSticker: vi.fn(),
  deleteServerSticker: vi.fn(),
}))
vi.mock('@/services/serverSticker/ServerStickerService', () => ({ default: stickerService }))

const server = { id: 's1', name: 'My Server' } as ChatServer
const OWL = serverSticker('e1', 'owl')

function mountForm(sticker: ServerSticker | undefined = OWL): VueWrapper {
  return mount(UpdateServerStickerForm, { props: { server, sticker } })
}

const nameInput = (wrapper: VueWrapper) => wrapper.find<HTMLInputElement>('#update-sticker-name')
const submitButton = (wrapper: VueWrapper) =>
  wrapper.find<HTMLButtonElement>('button[type="submit"]')
const alert = (wrapper: VueWrapper) => wrapper.find('[role="alert"]')
const fieldErrors = (wrapper: VueWrapper) =>
  wrapper.findAll('.custom-form-error:not([role="alert"])').map((p) => p.text())

async function submit(wrapper: VueWrapper, name: string) {
  await nameInput(wrapper).setValue(name)
  await wrapper.find('form').trigger('submit')
  await flushPromises()
}

describe('UpdateServerStickerForm.vue', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    setActivePinia(createPinia())
  })

  it('shows the image and the current name of the sticker', () => {
    const wrapper = mountForm()

    expect(wrapper.find('img').attributes('src')).toBe(OWL.url)
    expect(nameInput(wrapper).element.value).toBe('owl')
  })

  it('takes the name of another sticker when it changes', async () => {
    const wrapper = mountForm()

    await wrapper.setProps({ sticker: serverSticker('e2', 'party') })

    expect(nameInput(wrapper).element.value).toBe('party')
  })

  it('cannot be sent with an empty name', async () => {
    const wrapper = mountForm()

    await nameInput(wrapper).setValue('   ')

    expect(submitButton(wrapper).element.disabled).toBe(true)
  })

  it('renames the sticker, updates the store and emits success', async () => {
    const renamed = serverSticker('e1', 'big_owl')
    stickerService.updateServerSticker.mockResolvedValue(renamed)
    const store = serverStickersStore()
    store.byServer = { s1: { stickers: [OWL], loadedAt: Date.now() } }
    const wrapper = mountForm()

    await submit(wrapper, 'big_owl')

    expect(stickerService.updateServerSticker).toHaveBeenCalledWith({ name: 'big_owl' }, 's1', 'e1')
    expect(wrapper.emitted('success')).toEqual([[renamed]])
    expect(store.getStickers('s1').map((x) => x.name)).toEqual(['big_owl'])
  })

  it('shows the errors of the name below it and keeps the typed name', async () => {
    stickerService.updateServerSticker.mockRejectedValue(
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

    await submit(wrapper, 'party')

    expect(alert(wrapper).text()).toBe('Please review the form.')
    expect(fieldErrors(wrapper)).toEqual(['The name must have between 2 and 30 characters'])
    expect(nameInput(wrapper).element.value).toBe('party')
    expect(wrapper.emitted('success')).toBeUndefined()
  })

  it.each([
    [new ApiError(403, 'Forbidden'), 'You need the Manage Stickers permission.'],
    [new ApiError(404, 'The sticker does not exist'), 'The sticker does not exist'],
    [new ApiError(500, 'boom'), 'Something went wrong. Please try again.'],
  ])('shows the message of an API error (%s)', async (error, message) => {
    stickerService.updateServerSticker.mockRejectedValue(error)
    const wrapper = mountForm()

    await submit(wrapper, 'big_owl')

    expect(alert(wrapper).text()).toBe(message)
  })
})
