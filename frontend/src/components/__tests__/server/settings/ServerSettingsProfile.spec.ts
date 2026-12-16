import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest'
import { flushPromises, mount, RouterLinkStub, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia, type Pinia } from 'pinia'
import ServerSettingsProfile from '@/components/server/settings/ServerSettingsProfile.vue'
import { serverInfoStore } from '@/stores/serverInfo'
import { dateTimeMapper } from '@/services/common/utils'
import { ApiError, ServerPermissionType, ValidationError, type ChatServer } from '@/types'
import { ALL_PERMISSIONS, setPermissions } from '@/test-utils/permissions'

// ---------- mocks ----------

const mocks = vi.hoisted(() => ({
  serverService: { updateChatServer: vi.fn() },
  mediaFileService: { uploadFile: vi.fn() },
}))
vi.mock('@/services/chatServer/ChatServerService', () => ({ default: mocks.serverService }))
vi.mock('@/services/mediaFile/MediaFileService', () => ({ default: mocks.mediaFileService }))

const { serverService, mediaFileService } = mocks

// ---------- helpers ----------

const server = {
  id: 's1',
  name: 'My Server',
  description: 'A server to talk about Vue',
  createdAt: '2026-11-05T10:42:00Z',
} as ChatServer

let pinia: Pinia

// Pass null to mount it without a current server
function mountProfile(currentServer: ChatServer | null = server) {
  if (currentServer) serverInfoStore().setCurrentServerSettings(currentServer)
  return mount(ServerSettingsProfile, {
    global: { plugins: [pinia], stubs: { RouterLink: RouterLinkStub } },
  })
}

// Value shown under each label of the details list, e.g. { 'Server Name:': 'My Server' }
function details(wrapper: VueWrapper): Record<string, string> {
  return Object.fromEntries(
    wrapper.findAll('.border-bottom-1').map((row) => {
      const [label, value] = row.findAll('div')
      return [label!.text(), value!.text()]
    })
  )
}

// ---------- tests ----------

describe('ServerSettingsProfile.vue', () => {
  beforeEach(() => {
    pinia = createPinia()
    setActivePinia(pinia)
    // Dates are shown in the local time zone: fix it so the tests behave the same everywhere
    vi.stubEnv('TZ', 'Europe/Madrid')
  })

  afterEach(() => {
    vi.unstubAllEnvs()
  })

  describe('header', () => {
    it('links back to the server settings', () => {
      const wrapper = mountProfile()

      const link = wrapper.findComponent(RouterLinkStub)
      expect(link.props('to')).toEqual({ name: 'serverSettings' })
      expect(link.text()).toContain('Server Settings: My Server')
    })

    it('shows the page title', () => {
      const wrapper = mountProfile()

      expect(wrapper.find('h1').text()).toBe('Server Settings:')
    })
  })

  describe('server details', () => {
    it('shows the name, description and creation date of the current server', () => {
      const wrapper = mountProfile()

      expect(details(wrapper)).toEqual({
        'Server Profile Picture:': 'M',
        'Server Name:': 'My Server',
        'Server Description:': 'A server to talk about Vue',
        'Server Created:': dateTimeMapper('2026-11-05T10:42:00Z'),
      })
    })

    it('shows the creation date formatted, not the raw value', () => {
      const wrapper = mountProfile()

      expect(details(wrapper)['Server Created:']).not.toContain('2026-11-05T')
    })

    it('does not show the creation date when the server has none', () => {
      const wrapper = mountProfile({ ...server, createdAt: null })

      expect(details(wrapper)).not.toHaveProperty('Server Created:')
      expect(wrapper.text()).not.toContain('Server Created:')
    })

    it.each([
      ['has no description', undefined],
      ['has an empty description', ''],
    ])('shows "No description" when the server %s', (_, description) => {
      const wrapper = mountProfile({ ...server, description })

      expect(details(wrapper)['Server Description:']).toBe('No description')
    })

    it('updates when the current server changes', async () => {
      const wrapper = mountProfile()

      serverInfoStore().setCurrentServerSettings({ ...server, id: 's2', name: 'Other Server' })
      await wrapper.vm.$nextTick()

      expect(details(wrapper)['Server Name:']).toBe('Other Server')
    })
  })

  describe('without a current server', () => {
    it('shows only the header, without details', () => {
      const wrapper = mountProfile(null)

      expect(details(wrapper)).toEqual({})
      expect(wrapper.text()).not.toContain('Server Name:')
      expect(wrapper.find('h1').text()).toBe('Server Settings:')
      expect(wrapper.findComponent(RouterLinkStub).exists()).toBe(true)
    })
  })

  describe('without ModifyServer', () => {
    it.each([
      ['no permission', []],
      [
        'every other permission',
        ALL_PERMISSIONS.filter((p) => p !== ServerPermissionType.ModifyServer),
      ],
    ])('shows the details read only with %s', (_, permissions) => {
      const wrapper = mountProfile()
      setPermissions(...permissions)

      return wrapper.vm.$nextTick().then(() => {
        expect(wrapper.find('form').exists()).toBe(false)
        expect(wrapper.find('input').exists()).toBe(false)
        expect(wrapper.find('#change-server-picture').exists()).toBe(false)
        expect(details(wrapper)['Server Name:']).toBe('My Server')
      })
    })
  })

  describe('with ModifyServer', () => {
    const uploaded = {
      id: 'file-1',
      contentType: 'image/png',
      fileName: 'owl.png',
      bytesSize: 1000,
      url: 'https://media.test/owl.png',
    }

    async function mountEditable(currentServer: ChatServer = server) {
      // A copy: saving changes the server of the store
      const wrapper = mountProfile({ ...currentServer })
      setPermissions(ServerPermissionType.ModifyServer)
      await flushPromises()
      return wrapper
    }

    const nameInput = (wrapper: VueWrapper) => wrapper.find<HTMLInputElement>('#server-name')
    const submitButton = (wrapper: VueWrapper) =>
      wrapper.find<HTMLButtonElement>('button[type="submit"]')
    const revertButton = (wrapper: VueWrapper) =>
      wrapper.findAll('button').find((b) => b.text() === 'Revert Changes')
    const fieldErrors = (wrapper: VueWrapper) =>
      wrapper.findAll('.custom-form-error:not([role="alert"])').map((p) => p.text())
    const pictureSrc = (wrapper: VueWrapper) => wrapper.find('img').attributes('src')

    async function selectFile(
      wrapper: VueWrapper,
      file = new File(['x'], 'owl.png', { type: 'image/png' })
    ) {
      const input = wrapper.find('#server-picture-input')
      const files = { 0: file, length: 1, item: (i: number) => (i === 0 ? file : null) }
      Object.defineProperty(input.element, 'files', { value: files, configurable: true })
      await input.trigger('change')
      await flushPromises()
    }

    beforeEach(() => {
      vi.resetAllMocks()
    })

    it('shows a form with the current name, the picture and the read only details', async () => {
      const wrapper = await mountEditable({
        ...server,
        profilePicture: {
          mediaFileId: 'old',
          fileName: 'old.png',
          url: 'https://media.test/old.png',
        },
      })

      expect(wrapper.find('form#server-profile-form').exists()).toBe(true)
      expect(nameInput(wrapper).element.value).toBe('My Server')
      expect(nameInput(wrapper).attributes('maxlength')).toBe('50')
      expect(pictureSrc(wrapper)).toBe('https://media.test/old.png')
      expect(wrapper.find('#change-server-picture').text()).toBe('Change Profile picture')
      expect(wrapper.text()).toContain('A server to talk about Vue')
      expect(wrapper.text()).toContain(dateTimeMapper('2026-11-05T10:42:00Z'))
    })

    it('does not show the buttons to save or revert until something changes', async () => {
      const wrapper = await mountEditable()

      expect(submitButton(wrapper).exists()).toBe(false)
      expect(revertButton(wrapper)).toBeUndefined()

      await nameInput(wrapper).setValue('My Server renamed')

      expect(submitButton(wrapper).text()).toBe('Update Server')
      expect(submitButton(wrapper).element.disabled).toBe(false)
      expect(revertButton(wrapper)).toBeDefined()
    })

    it('does not count spaces around the same name as a change', async () => {
      const wrapper = await mountEditable()

      await nameInput(wrapper).setValue('  My Server  ')

      expect(submitButton(wrapper).exists()).toBe(false)
    })

    it('cannot save an empty name', async () => {
      const wrapper = await mountEditable()

      await nameInput(wrapper).setValue('   ')
      await wrapper.find('form').trigger('submit')
      await flushPromises()

      expect(submitButton(wrapper).element.disabled).toBe(true)
      expect(serverService.updateChatServer).not.toHaveBeenCalled()
    })

    it('saves the trimmed name without a picture and shows it everywhere', async () => {
      serverService.updateChatServer.mockResolvedValueOnce({ ...server, name: 'New name' })
      const wrapper = await mountEditable()
      serverInfoStore().addChatServer({ ...server })

      await nameInput(wrapper).setValue('  New name  ')
      await wrapper.find('form').trigger('submit')
      await flushPromises()

      expect(serverService.updateChatServer).toHaveBeenCalledExactlyOnceWith('s1', {
        name: 'New name',
        profilePictureId: undefined,
      })
      expect(serverInfoStore().currentServer?.name).toBe('New name')
      expect(serverInfoStore().servers[0]!.name).toBe('New name')
      expect(nameInput(wrapper).element.value).toBe('New name')
      expect(submitButton(wrapper).exists()).toBe(false)
    })

    it('uploads a picture, previews it and saves it with the name', async () => {
      mediaFileService.uploadFile.mockResolvedValueOnce(uploaded)
      const picture = {
        mediaFileId: 'file-1',
        fileName: 'owl.png',
        url: 'https://media.test/signed-owl.png',
      }
      serverService.updateChatServer.mockResolvedValueOnce({ ...server, profilePicture: picture })
      const wrapper = await mountEditable()

      await selectFile(wrapper)

      expect(mediaFileService.uploadFile).toHaveBeenCalledOnce()
      expect(pictureSrc(wrapper)).toBe('https://media.test/owl.png')
      expect(submitButton(wrapper).exists()).toBe(true)

      await wrapper.find('form').trigger('submit')
      await flushPromises()

      expect(serverService.updateChatServer).toHaveBeenCalledExactlyOnceWith('s1', {
        name: 'My Server',
        profilePictureId: 'file-1',
      })
      expect(serverInfoStore().currentServer?.profilePicture).toEqual(picture)
      expect(pictureSrc(wrapper)).toBe('https://media.test/signed-owl.png')
      expect(submitButton(wrapper).exists()).toBe(false)
    })

    it('opens the file picker from the button and from the picture', async () => {
      const wrapper = await mountEditable()
      const input = wrapper.find<HTMLInputElement>('#server-picture-input')
      const click = vi.spyOn(input.element, 'click')

      await wrapper.find('#change-server-picture').trigger('click')
      await wrapper.find('.h-40').trigger('click')

      expect(click).toHaveBeenCalledTimes(2)
      expect(input.attributes('accept')).not.toContain('svg')
    })

    it('rejects a file type that is not a valid picture without saving anything', async () => {
      mediaFileService.uploadFile.mockResolvedValueOnce({
        ...uploaded,
        contentType: 'image/svg+xml',
      })
      const wrapper = await mountEditable()

      await selectFile(wrapper, new File(['x'], 'owl.svg', { type: 'image/svg+xml' }))

      expect(fieldErrors(wrapper)).toEqual([
        'This file type is not valid for the server profile picture',
      ])
      expect(wrapper.find('img').exists()).toBe(false)
      expect(submitButton(wrapper).exists()).toBe(false)
    })

    it('shows an error when the upload fails', async () => {
      mediaFileService.uploadFile.mockRejectedValueOnce(new Error('network'))
      const wrapper = await mountEditable()

      await selectFile(wrapper)

      expect(fieldErrors(wrapper)).toEqual(['The picture could not be uploaded. Please try again.'])
      expect(submitButton(wrapper).exists()).toBe(false)
    })

    it('reverts the name and the uploaded picture', async () => {
      mediaFileService.uploadFile.mockResolvedValueOnce(uploaded)
      const wrapper = await mountEditable()
      await nameInput(wrapper).setValue('Something else')
      await selectFile(wrapper)

      await revertButton(wrapper)!.trigger('click')

      expect(nameInput(wrapper).element.value).toBe('My Server')
      expect(wrapper.find('img').exists()).toBe(false)
      expect(submitButton(wrapper).exists()).toBe(false)
      expect(serverService.updateChatServer).not.toHaveBeenCalled()
    })

    it('shows the errors of each field when the server rejects the request', async () => {
      serverService.updateChatServer.mockRejectedValueOnce(
        new ValidationError(
          [
            {
              propertyName: 'Name',
              errorCode: 'MinimumLengthValidator',
              errorMessage: 'Too short',
            },
            {
              propertyName: 'ProfilePictureId',
              errorCode: 'Predicate',
              errorMessage: 'Invalid profile picture file',
            },
          ],
          400
        )
      )
      const wrapper = await mountEditable()

      await nameInput(wrapper).setValue('abcd')
      await wrapper.find('form').trigger('submit')
      await flushPromises()

      expect(wrapper.find('[role="alert"]').text()).toBe('Please review the form.')
      expect(fieldErrors(wrapper)).toEqual(['Invalid profile picture file', 'Too short'])
      // Nothing changes until it is saved
      expect(serverInfoStore().currentServer?.name).toBe('My Server')
      expect(nameInput(wrapper).element.value).toBe('abcd')
    })

    it.each([
      ['a 403 (the permission was removed)', new ApiError(403, 'Forbidden'), 'Forbidden'],
      ['a server error', new ApiError(500, 'boom'), 'Something went wrong. Please try again.'],
      ['a network error', new Error('network'), 'Something went wrong. Please try again.'],
    ])('shows a general error after %s', async (_, error, message) => {
      serverService.updateChatServer.mockRejectedValueOnce(error)
      const wrapper = await mountEditable()

      await nameInput(wrapper).setValue('New name')
      await wrapper.find('form').trigger('submit')
      await flushPromises()

      expect(wrapper.find('[role="alert"]').text()).toBe(message)
      expect(serverInfoStore().currentServer?.name).toBe('My Server')
      expect(submitButton(wrapper).element.disabled).toBe(false)
    })

    it('disables the form while saving', async () => {
      let resolve!: (value: ChatServer) => void
      serverService.updateChatServer.mockReturnValueOnce(new Promise((r) => (resolve = r)))
      const wrapper = await mountEditable()

      await nameInput(wrapper).setValue('New name')
      await wrapper.find('form').trigger('submit')
      await wrapper.find('form').trigger('submit')

      expect(submitButton(wrapper).element.disabled).toBe(true)
      expect(nameInput(wrapper).element.disabled).toBe(true)
      expect(serverService.updateChatServer).toHaveBeenCalledOnce()

      resolve({ ...server, name: 'New name' })
      await flushPromises()
      expect(nameInput(wrapper).element.disabled).toBe(false)
    })

    it('starts again from the values of another server when the current server changes', async () => {
      const wrapper = await mountEditable()
      await nameInput(wrapper).setValue('Unsaved name')

      serverInfoStore().setCurrentServerSettings({ ...server, id: 's2', name: 'Other Server' })
      setPermissions(ServerPermissionType.ModifyServer)
      await flushPromises()

      expect(nameInput(wrapper).element.value).toBe('Other Server')
      expect(submitButton(wrapper).exists()).toBe(false)
    })
  })
})
