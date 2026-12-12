import { describe, it, expect, vi, beforeEach } from 'vitest'
import { mount, flushPromises, type VueWrapper } from '@vue/test-utils'
import { defineComponent, h, ref } from 'vue'
import { createPinia, setActivePinia, type Pinia } from 'pinia'
import { createMemoryHistory, createRouter, RouterView, type Router } from 'vue-router'
import RoleSettings from '@/components/server/settings/roles/RoleSettings.vue'
import { serverInfoStore } from '@/stores/serverInfo'
import {
  ApiError,
  ServerPermissionType,
  ServerRoleType,
  ValidationError,
  type ChatServer,
  type ServerRole,
} from '@/types'
import { ALL_PERMISSIONS, permissionName, setPermissions } from '@/test-utils/permissions'

// ---------- mocks ----------

const permissionsService = vi.hoisted(() => ({
  updateServerRole: vi.fn(),
  deleteServerRole: vi.fn(),
}))
vi.mock('@/services/permissions/PermissionsService', () => ({ default: permissionsService }))

// ---------- helpers ----------

const server = { id: 's1', name: 'My Server' } as ChatServer

function role(type = ServerRoleType.Custom, name = 'Mods'): ServerRole {
  return { id: 'r1', chatServerId: 's1', name, type, createdAt: '2026-11-05T10:42:00Z' }
}

let pinia: Pinia
let router: Router
// The role given to RoleSettings with v-model:role, as RoleSettingsSections does
const currentRole = ref<ServerRole>()

// Rendered by the roleSettings route, so RoleSettings is unmounted when it leaves the route
const RoleSettingsPage = defineComponent({
  render: () =>
    h(RoleSettings, {
      role: currentRole.value,
      'onUpdate:role': (r: ServerRole | undefined) => (currentRole.value = r),
    }),
})

function createTestRouter(): Router {
  const placeholder = defineComponent({ render: () => h('p') })
  return createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/settings/server/:serverId/roles', name: 'serverRoles', component: placeholder },
      {
        path: '/settings/server/:serverId/roles/:roleId',
        name: 'roleSettingsSections',
        component: placeholder,
      },
      {
        path: '/settings/server/:serverId/roles/:roleId/settings',
        name: 'roleSettings',
        component: RoleSettingsPage,
      },
    ],
  })
}

async function mountSettings(permissions: ServerPermissionType[], serverRole: ServerRole = role()) {
  serverInfoStore().setCurrentServerSettings(server)
  setPermissions(...permissions)
  await router.push('/settings/server/s1/roles/r1/settings')
  await router.isReady()
  currentRole.value = serverRole
  const wrapper = mount(defineComponent({ render: () => h(RouterView) }), {
    global: { plugins: [pinia, router], directives: { tooltip: {} } },
  })
  await flushPromises()
  return wrapper
}

const nameInput = (wrapper: VueWrapper) => wrapper.find<HTMLInputElement>('input#update-role-name')
const updateButton = (wrapper: VueWrapper) =>
  wrapper.find<HTMLButtonElement>('button[type="submit"]')
const deleteButton = (wrapper: VueWrapper) =>
  wrapper.find<HTMLButtonElement>('button.button-action-danger')
const alert = (wrapper: VueWrapper) => wrapper.find('[role="alert"]')

async function submit(wrapper: VueWrapper, name?: string) {
  if (name !== undefined) await nameInput(wrapper).setValue(name)
  await wrapper.find('form').trigger('submit')
  await flushPromises()
}

// ---------- tests ----------

describe('RoleSettings.vue', () => {
  beforeEach(() => {
    pinia = createPinia()
    setActivePinia(pinia)
    router = createTestRouter()
    vi.resetAllMocks()
  })

  it('shows the role type', async () => {
    const wrapper = await mountSettings([ServerPermissionType.ModifyRoles])

    expect(wrapper.text()).toContain('Role Type:')
    expect(wrapper.text()).toContain('Custom')
  })

  describe('rename (ModifyRoles)', () => {
    it('a user with ModifyRoles can rename a custom role', async () => {
      permissionsService.updateServerRole.mockResolvedValueOnce(role(ServerRoleType.Custom, 'New'))
      const wrapper = await mountSettings([ServerPermissionType.ModifyRoles])

      expect(nameInput(wrapper).element.value).toBe('Mods')
      await submit(wrapper, '  New  ')

      expect(permissionsService.updateServerRole).toHaveBeenCalledExactlyOnceWith(
        { name: 'New' },
        's1',
        'r1'
      )
      expect(currentRole.value).toEqual(role(ServerRoleType.Custom, 'New'))
      expect(nameInput(wrapper).element.value).toBe('New')
    })

    it('a user without ModifyRoles sees the name as text, without input nor Update', async () => {
      const wrapper = await mountSettings([ServerPermissionType.DeleteRoles])

      expect(nameInput(wrapper).exists()).toBe(false)
      expect(updateButton(wrapper).exists()).toBe(false)
      expect(wrapper.text()).toContain('Mods')
    })

    it.each(
      ALL_PERMISSIONS.filter((p) => p != ServerPermissionType.ModifyRoles).map((p) => [
        permissionName(p),
        p,
      ])
    )('a user with only %s cannot rename', async (_, permission) => {
      const wrapper = await mountSettings([permission as ServerPermissionType])

      expect(nameInput(wrapper).exists()).toBe(false)
      expect(updateButton(wrapper).exists()).toBe(false)
    })

    it('shows the message of a 403 when ModifyRoles was lost', async () => {
      permissionsService.updateServerRole.mockRejectedValueOnce(
        new ApiError(403, 'Missing permission: ModifyRoles')
      )
      const wrapper = await mountSettings([ServerPermissionType.ModifyRoles])

      await submit(wrapper, 'New')

      expect(alert(wrapper).text()).toBe('Missing permission: ModifyRoles')
      expect(currentRole.value?.name).toBe('Mods')
    })

    it('shows the errors of a duplicated name', async () => {
      permissionsService.updateServerRole.mockRejectedValueOnce(
        new ValidationError(
          [{ propertyName: 'Name', errorCode: 'Duplicated', errorMessage: 'Name already used' }],
          400
        )
      )
      const wrapper = await mountSettings([ServerPermissionType.ModifyRoles])

      await submit(wrapper, 'Admin')

      expect(alert(wrapper).text()).toBe('Please review the form.')
      expect(wrapper.find('.custom-form-error:not([role="alert"])').text()).toBe(
        'Name already used'
      )
    })

    it('does not send an empty name', async () => {
      const wrapper = await mountSettings([ServerPermissionType.ModifyRoles])

      await submit(wrapper, '   ')

      expect(updateButton(wrapper).element.disabled).toBe(true)
      expect(permissionsService.updateServerRole).not.toHaveBeenCalled()
    })
  })

  describe('delete (DeleteRoles)', () => {
    it('a user with DeleteRoles deletes a custom role and goes back to the roles', async () => {
      permissionsService.deleteServerRole.mockResolvedValueOnce(undefined)
      const wrapper = await mountSettings([ServerPermissionType.DeleteRoles])

      await deleteButton(wrapper).trigger('click')
      await flushPromises()

      expect(permissionsService.deleteServerRole).toHaveBeenCalledExactlyOnceWith('s1', 'r1')
      expect(router.currentRoute.value.name).toBe('serverRoles')
      expect(router.currentRoute.value.params).toEqual({ serverId: 's1' })
    })

    it('a user without DeleteRoles does not see Delete', async () => {
      const wrapper = await mountSettings([ServerPermissionType.ModifyRoles])

      expect(deleteButton(wrapper).exists()).toBe(false)
    })

    it.each(
      ALL_PERMISSIONS.filter((p) => p != ServerPermissionType.DeleteRoles).map((p) => [
        permissionName(p),
        p,
      ])
    )('a user with only %s cannot delete', async (_, permission) => {
      const wrapper = await mountSettings([permission as ServerPermissionType])

      expect(deleteButton(wrapper).exists()).toBe(false)
    })

    it('stays on the page and shows the message when the delete fails', async () => {
      permissionsService.deleteServerRole.mockRejectedValueOnce(
        new ApiError(403, 'Missing permission: DeleteRoles')
      )
      const wrapper = await mountSettings([ServerPermissionType.DeleteRoles])

      await deleteButton(wrapper).trigger('click')
      await flushPromises()

      expect(alert(wrapper).text()).toBe('Missing permission: DeleteRoles')
      expect(router.currentRoute.value.name).toBe('roleSettings')
    })
  })

  describe('system roles', () => {
    it.each([
      ['Admin', ServerRoleType.Admin],
      ['Member', ServerRoleType.Default],
    ])('the %s role cannot be renamed nor deleted, even by an admin', async (name, type) => {
      const wrapper = await mountSettings(ALL_PERMISSIONS, role(type, name))

      expect(nameInput(wrapper).exists()).toBe(false)
      expect(updateButton(wrapper).exists()).toBe(false)
      expect(deleteButton(wrapper).exists()).toBe(false)
      expect(wrapper.text()).toContain(name)
    })
  })

  it('an admin (all the permissions) can rename and delete a custom role', async () => {
    const wrapper = await mountSettings(ALL_PERMISSIONS)

    expect(nameInput(wrapper).exists()).toBe(true)
    expect(updateButton(wrapper).exists()).toBe(true)
    expect(deleteButton(wrapper).exists()).toBe(true)
  })

  it('hides the actions when the permissions are lost', async () => {
    const wrapper = await mountSettings(ALL_PERMISSIONS)

    setPermissions()
    await flushPromises()

    expect(updateButton(wrapper).exists()).toBe(false)
    expect(deleteButton(wrapper).exists()).toBe(false)
  })
})
