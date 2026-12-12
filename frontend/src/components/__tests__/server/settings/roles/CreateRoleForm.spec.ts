import { describe, it, expect, vi, beforeEach } from 'vitest'
import { mount, flushPromises, type VueWrapper } from '@vue/test-utils'
import CreateRoleForm from '@/components/server/settings/roles/CreateRoleForm.vue'
import { ApiError, ServerRoleType, ValidationError, type ChatServer } from '@/types'

const permissionsService = vi.hoisted(() => ({ createServerRole: vi.fn() }))
vi.mock('@/services/permissions/PermissionsService', () => ({ default: permissionsService }))

const server = { id: 's1', name: 'My Server' } as ChatServer

function mountForm(props: { server?: ChatServer | null } = { server }) {
  return mount(CreateRoleForm, { props })
}

const input = (wrapper: VueWrapper) => wrapper.find<HTMLInputElement>('input#create-role-name')
const submitButton = (wrapper: VueWrapper) =>
  wrapper.find<HTMLButtonElement>('button[type="submit"]')
const alert = (wrapper: VueWrapper) => wrapper.find('[role="alert"]')

async function submit(wrapper: VueWrapper, name?: string) {
  if (name !== undefined) await input(wrapper).setValue(name)
  await wrapper.find('form').trigger('submit')
  await flushPromises()
}

describe('CreateRoleForm.vue', () => {
  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('shows the name of the server', () => {
    expect(mountForm().text()).toContain('Server: My Server')
  })

  it('is disabled until a name is typed', async () => {
    const wrapper = mountForm()
    expect(submitButton(wrapper).element.disabled).toBe(true)

    await input(wrapper).setValue('   ')
    expect(submitButton(wrapper).element.disabled).toBe(true)

    await input(wrapper).setValue('Mods')
    expect(submitButton(wrapper).element.disabled).toBe(false)
  })

  it('creates the role in the server with the trimmed name and emits it', async () => {
    const created = { id: 'r1', chatServerId: 's1', name: 'Mods', type: ServerRoleType.Custom }
    permissionsService.createServerRole.mockResolvedValueOnce(created)
    const wrapper = mountForm()

    await submit(wrapper, '  Mods  ')

    expect(permissionsService.createServerRole).toHaveBeenCalledExactlyOnceWith(
      { name: 'Mods' },
      's1'
    )
    expect(wrapper.emitted('success')).toEqual([[created]])
    expect(input(wrapper).element.value).toBe('')
  })

  it('does nothing without a server', async () => {
    const wrapper = mountForm({ server: null })

    await submit(wrapper, 'Mods')

    expect(permissionsService.createServerRole).not.toHaveBeenCalled()
  })

  it('shows the message of a 403 (the user lost CreateRoles) and does not emit', async () => {
    permissionsService.createServerRole.mockRejectedValueOnce(
      new ApiError(403, 'Missing permission: CreateRoles')
    )
    const wrapper = mountForm()

    await submit(wrapper, 'Mods')

    expect(alert(wrapper).text()).toBe('Missing permission: CreateRoles')
    expect(wrapper.emitted('success')).toBeUndefined()
    expect(input(wrapper).element.value).toBe('Mods')
  })

  it('shows the errors of the name for a validation error (e.g. a duplicated name)', async () => {
    permissionsService.createServerRole.mockRejectedValueOnce(
      new ValidationError(
        [
          {
            propertyName: 'Name',
            errorCode: 'Duplicated',
            errorMessage: 'The role already exists',
          },
        ],
        400
      )
    )
    const wrapper = mountForm()

    await submit(wrapper, 'Admin')

    expect(alert(wrapper).text()).toBe('Please review the form.')
    expect(wrapper.findAll('.custom-form-error:not([role="alert"])').map((p) => p.text())).toEqual([
      'The role already exists',
    ])
  })

  it('shows a generic message for a server error', async () => {
    permissionsService.createServerRole.mockRejectedValueOnce(new ApiError(500, 'boom'))
    const wrapper = mountForm()

    await submit(wrapper, 'Mods')

    expect(alert(wrapper).text()).toBe('Something went wrong. Please try again.')
  })

  it('cleanForm removes the name and the errors', async () => {
    permissionsService.createServerRole.mockRejectedValueOnce(new ApiError(403, 'Forbidden'))
    const wrapper = mountForm()
    await submit(wrapper, 'Mods')

    ;(wrapper.vm as unknown as { cleanForm: () => void }).cleanForm()
    await flushPromises()

    expect(input(wrapper).element.value).toBe('')
    expect(alert(wrapper).exists()).toBe(false)
  })
})
