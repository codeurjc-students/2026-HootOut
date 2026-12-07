import { describe, it, expect, vi, beforeEach } from 'vitest'
import { mount, flushPromises, RouterLinkStub, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia, type Pinia } from 'pinia'
import RolePermissions from '@/components/server/settings/roles/RolePermissions.vue'
import { serverInfoStore } from '@/stores/serverInfo'
import {
  ServerPermissionType,
  ServerPermissionTypeMapper,
  ServerRoleType,
  type ChatServer,
  type ServerRole,
} from '@/types'
import { ALL_PERMISSIONS, permissionName } from '@/test-utils/permissions'

// ---------- mocks ----------

const permissionsService = vi.hoisted(() => ({
  getUserPermissions: vi.fn(),
  getRolePermissions: vi.fn(),
  updateRolePermissions: vi.fn(),
}))
vi.mock('@/services/permissions/PermissionsService', () => ({ default: permissionsService }))

// ---------- helpers ----------

const server = { id: 's1', name: 'My Server' } as ChatServer

function role(type = ServerRoleType.Custom, name = 'Mods'): ServerRole {
  return { id: 'r1', chatServerId: 's1', name, type }
}

let pinia: Pinia

// The component loads the permissions of the user and of the role when it is mounted
async function mountPermissions(
  userPermissions: ServerPermissionType[],
  rolePermissions: ServerPermissionType[] = [],
  serverRole: ServerRole = role()
) {
  serverInfoStore().setCurrentServerSettings(server)
  permissionsService.getUserPermissions.mockResolvedValue(userPermissions)
  permissionsService.getRolePermissions.mockResolvedValue(rolePermissions)
  const wrapper = mount(RolePermissions, {
    props: { role: serverRole },
    global: { plugins: [pinia], stubs: { RouterLink: RouterLinkStub } },
  })
  await flushPromises()
  return wrapper
}

const toggle = (wrapper: VueWrapper, permission: ServerPermissionType) =>
  wrapper.find<HTMLInputElement>(`input#permission-${permission}`)
const toggles = (wrapper: VueWrapper) => wrapper.findAll<HTMLInputElement>('input[type="checkbox"]')
const saveButton = (wrapper: VueWrapper) =>
  wrapper.findAll('button').find((b) => b.text() === 'Save Changes')
const enabledToggles = (wrapper: VueWrapper) =>
  ALL_PERMISSIONS.filter((p) => !toggle(wrapper, p).element.disabled)

async function save(wrapper: VueWrapper) {
  await saveButton(wrapper)!.trigger('click')
  await flushPromises()
}

const MODIFY = ServerPermissionType.ModifyRoles

// ---------- tests ----------

describe('RolePermissions.vue', () => {
  beforeEach(() => {
    pinia = createPinia()
    setActivePinia(pinia)
    vi.resetAllMocks()
    permissionsService.updateRolePermissions.mockResolvedValue([])
  })

  describe('loading', () => {
    it('loads the permissions of the user in the server and the ones of the role', async () => {
      await mountPermissions([MODIFY])

      expect(permissionsService.getUserPermissions).toHaveBeenCalledWith('s1')
      expect(permissionsService.getRolePermissions).toHaveBeenCalledExactlyOnceWith('s1', 'r1')
    })

    it('shows a switch for each permission, without Undefined', async () => {
      const wrapper = await mountPermissions(ALL_PERMISSIONS)

      expect(toggles(wrapper)).toHaveLength(ALL_PERMISSIONS.length)
      expect(toggle(wrapper, ServerPermissionType.Undefined).exists()).toBe(false)
      ALL_PERMISSIONS.forEach((p) =>
        expect(wrapper.text()).toContain(ServerPermissionTypeMapper(p))
      )
    })

    it('turns on only the permissions of the role', async () => {
      const wrapper = await mountPermissions(ALL_PERMISSIONS, [
        ServerPermissionType.SendMessages,
        ServerPermissionType.CreateChannels,
      ])

      const on = ALL_PERMISSIONS.filter((p) => toggle(wrapper, p).element.checked)
      expect(on).toEqual([ServerPermissionType.SendMessages, ServerPermissionType.CreateChannels])
    })
  })

  describe('which permissions can be changed', () => {
    it('an admin (all the permissions) can change every permission of a custom role', async () => {
      const wrapper = await mountPermissions(ALL_PERMISSIONS)

      expect(enabledToggles(wrapper)).toEqual(ALL_PERMISSIONS)
      expect(saveButton(wrapper)).toBeDefined()
    })

    it('a user with ModifyRoles can only change the permissions they have', async () => {
      const wrapper = await mountPermissions([MODIFY, ServerPermissionType.SendMessages])

      expect(enabledToggles(wrapper)).toEqual([ServerPermissionType.SendMessages, MODIFY])
    })

    it('a user with only ModifyRoles can only change ModifyRoles', async () => {
      const wrapper = await mountPermissions([MODIFY])

      expect(enabledToggles(wrapper)).toEqual([MODIFY])
    })

    it.each([['Admin', ServerRoleType.Admin]])(
      'nothing can be changed on the %s role, not even by an admin',
      async (name, type) => {
        const wrapper = await mountPermissions(ALL_PERMISSIONS, ALL_PERMISSIONS, role(type, name))

        expect(enabledToggles(wrapper)).toEqual([])
        expect(saveButton(wrapper)).toBeUndefined()
      }
    )

    it('the Member role can be changed', async () => {
      const wrapper = await mountPermissions(
        ALL_PERMISSIONS,
        [ServerPermissionType.SendMessages],
        role(ServerRoleType.Default, 'Member')
      )

      expect(enabledToggles(wrapper)).toEqual(ALL_PERMISSIONS)
      expect(saveButton(wrapper)).toBeDefined()
    })
  })

  describe('without ModifyRoles', () => {
    it('does not show the permissions nor the Save button without permissions', async () => {
      const wrapper = await mountPermissions([])

      expect(toggles(wrapper)).toHaveLength(0)
      expect(saveButton(wrapper)).toBeUndefined()
    })

    it.each(ALL_PERMISSIONS.filter((p) => p != MODIFY).map((p) => [permissionName(p), p]))(
      'does not show the permissions nor Save with only %s',
      async (_, permission) => {
        const wrapper = await mountPermissions([permission as ServerPermissionType])

        expect(toggles(wrapper)).toHaveLength(0)
        expect(saveButton(wrapper)).toBeUndefined()
      }
    )
  })

  describe('save', () => {
    it('adds the turned on permissions and removes the turned off ones', async () => {
      const wrapper = await mountPermissions(ALL_PERMISSIONS, [ServerPermissionType.SendMessages])

      await toggle(wrapper, ServerPermissionType.SendMessages).setValue(false)
      await toggle(wrapper, ServerPermissionType.CreateChannels).setValue(true)
      await save(wrapper)

      const [request, serverId, roleId] = permissionsService.updateRolePermissions.mock.calls[0]!
      expect(serverId).toBe('s1')
      expect(roleId).toBe('r1')
      expect(request.addPermissions).toEqual([ServerPermissionType.CreateChannels])
      expect(request.removePermissions).toEqual(
        ALL_PERMISSIONS.filter((p) => p != ServerPermissionType.CreateChannels)
      )
    })

    it('only sends the permissions the user has', async () => {
      const wrapper = await mountPermissions(
        [MODIFY, ServerPermissionType.SendMessages],
        // The role has a permission the user does not have: it is not touched
        [ServerPermissionType.AddMembers]
      )

      await toggle(wrapper, ServerPermissionType.SendMessages).setValue(true)
      await save(wrapper)

      expect(permissionsService.updateRolePermissions).toHaveBeenCalledExactlyOnceWith(
        { addPermissions: [ServerPermissionType.SendMessages], removePermissions: [MODIFY] },
        's1',
        'r1'
      )
    })

    it('reloads the permissions of the user and of the role after saving', async () => {
      const wrapper = await mountPermissions(ALL_PERMISSIONS)
      permissionsService.getRolePermissions.mockResolvedValueOnce([
        ServerPermissionType.CreateChannels,
      ])

      await toggle(wrapper, ServerPermissionType.CreateChannels).setValue(true)
      await save(wrapper)

      expect(permissionsService.getUserPermissions).toHaveBeenCalledTimes(2)
      expect(permissionsService.getRolePermissions).toHaveBeenCalledTimes(2)
      expect(toggle(wrapper, ServerPermissionType.CreateChannels).element.checked).toBe(true)
    })

    it('updates the permissions of the user when they edit their own role', async () => {
      // The user removes ModifyRoles from their own role: the page stops showing the list
      const wrapper = await mountPermissions([MODIFY], [MODIFY])
      permissionsService.getUserPermissions.mockResolvedValue([])

      await toggle(wrapper, MODIFY).setValue(false)
      await save(wrapper)

      expect(serverInfoStore().serverPermissions).toEqual([])
      expect(toggles(wrapper)).toHaveLength(0)
    })
  })
})
