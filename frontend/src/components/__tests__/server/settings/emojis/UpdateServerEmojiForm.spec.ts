import { describe, it, expect, vi, beforeEach } from 'vitest'
import { mount, flushPromises, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import UpdateServerEmojiForm from '@/components/server/settings/emojis/UpdateServerEmojiForm.vue'
import { serverEmojisStore } from '@/stores/serverEmojis'
import { ApiError, ValidationError, type ChatServer, type ServerEmoji } from '@/types'
import { serverEmoji } from '@/test-utils/serverEmojis'

const emojiService = vi.hoisted(() => ({
  getServerEmojis: vi.fn(),
  createServerEmoji: vi.fn(),
  updateServerEmoji: vi.fn(),
  deleteServerEmoji: vi.fn(),
}))
vi.mock('@/services/serverEmoji/ServerEmojiService', () => ({ default: emojiService }))

const server = { id: 's1', name: 'My Server' } as ChatServer
const OWL = serverEmoji('e1', 'owl')

function mountForm(emoji: ServerEmoji | undefined = OWL): VueWrapper {
  return mount(UpdateServerEmojiForm, { props: { server, emoji } })
}

const nameInput = (wrapper: VueWrapper) => wrapper.find<HTMLInputElement>('#update-emoji-name')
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

describe('UpdateServerEmojiForm.vue', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    setActivePinia(createPinia())
  })

  it('shows the image and the current name of the emoji', () => {
    const wrapper = mountForm()

    expect(wrapper.find('img').attributes('src')).toBe(OWL.url)
    expect(nameInput(wrapper).element.value).toBe('owl')
  })

  it('takes the name of another emoji when it changes', async () => {
    const wrapper = mountForm()

    await wrapper.setProps({ emoji: serverEmoji('e2', 'party') })

    expect(nameInput(wrapper).element.value).toBe('party')
  })

  it('cannot be sent with an empty name', async () => {
    const wrapper = mountForm()

    await nameInput(wrapper).setValue('   ')

    expect(submitButton(wrapper).element.disabled).toBe(true)
  })

  it('renames the emoji, updates the store and emits success', async () => {
    const renamed = serverEmoji('e1', 'big_owl')
    emojiService.updateServerEmoji.mockResolvedValue(renamed)
    const store = serverEmojisStore()
    store.byServer = { s1: { emojis: [OWL], loadedAt: Date.now() } }
    const wrapper = mountForm()

    await submit(wrapper, 'big_owl')

    expect(emojiService.updateServerEmoji).toHaveBeenCalledWith({ name: 'big_owl' }, 's1', 'e1')
    expect(wrapper.emitted('success')).toEqual([[renamed]])
    expect(store.getEmojis('s1').map((x) => x.name)).toEqual(['big_owl'])
  })

  it('shows the errors of the name below it and keeps the typed name', async () => {
    emojiService.updateServerEmoji.mockRejectedValue(
      new ValidationError(
        [
          {
            propertyName: 'Name',
            errorCode: 'Duplicated',
            errorMessage: 'There is an emoji with that name already',
          },
        ],
        400
      )
    )
    const wrapper = mountForm()

    await submit(wrapper, 'party')

    expect(alert(wrapper).text()).toBe('Please review the form.')
    expect(fieldErrors(wrapper)).toEqual(['There is an emoji with that name already'])
    expect(nameInput(wrapper).element.value).toBe('party')
    expect(wrapper.emitted('success')).toBeUndefined()
  })

  it.each([
    [new ApiError(403, 'Forbidden'), 'You need the Manage Emojis permission.'],
    [new ApiError(404, 'The emoji does not exist'), 'The emoji does not exist'],
    [new ApiError(500, 'boom'), 'Something went wrong. Please try again.'],
  ])('shows the message of an API error (%s)', async (error, message) => {
    emojiService.updateServerEmoji.mockRejectedValue(error)
    const wrapper = mountForm()

    await submit(wrapper, 'big_owl')

    expect(alert(wrapper).text()).toBe(message)
  })
})
