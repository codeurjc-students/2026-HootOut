import { describe, it, expect, vi, beforeEach } from 'vitest'
import { mount, flushPromises, type VueWrapper } from '@vue/test-utils'
import { defineComponent, h } from 'vue'
import { createPinia, setActivePinia, type Pinia } from 'pinia'
import { createMemoryHistory, createRouter, RouterView, type Router } from 'vue-router'
import RolesList from '@/components/server/settings/RolesList.vue'
import { serverInfoStore } from '@/stores/serverInfo'
import {
  ServerPermissionType,
  ServerRoleType,
  type ChatServer,
  type PageResult,
  type ServerRole,
} from '@/types'
import { ALL_PERMISSIONS, permissionName, setPermissions } from '@/test-utils/permissions'

// ---------- mocks ----------

const mocks = vi.hoisted(() => ({
  permissionsService: { getServerRoles: vi.fn(), deleteServerRole: vi.fn() },
  ws: { tryReconnect: vi.fn() },
}))
vi.mock('@/services/permissions/PermissionsService', () => ({
  default: mocks.permissionsService,
}))
vi.mock('@/services/common/websocketsMessage/WebSocketsMessageService', () => ({
  default: mocks.ws,
}))

const { permissionsService } = mocks

// ---------- stubs ----------

const modal = { open: vi.fn(), close: vi.fn() }
const ModalStub = defineComponent({
  name: 'Modal',
  props: { title: { type: String, required: true } },
  setup(props, { expose, slots }) {
    expose(modal)
    return () => h('div', { class: 'modal-stub' }, [h('h3', props.title), slots.body?.()])
  },
})

const CreateRoleFormStub = defineComponent({
  name: 'CreateRoleForm',
  props: { server: Object },
  emits: ['success'],
  setup: () => () => h('form', { class: 'create-role-form-stub' }),
})

// ---------- helpers ----------

const server = { id: 's1', name: 'My Server' } as ChatServer

function role(id: string, type = ServerRoleType.Custom, name = id): ServerRole {
  return { id, chatServerId: 's1', name, type, createdAt: '2026-11-05T10:42:00Z' }
}

// The roles every server has (Admin and Member) and two custom ones
const ROLES = [
  role('admin', ServerRoleType.Admin, 'Admin'),
  role('member', ServerRoleType.Default, 'Member'),
  role('mods', ServerRoleType.Custom, 'Mods'),
  role('vip', ServerRoleType.Custom, 'VIP'),
]

function page(items: ServerRole[]): PageResult<ServerRole> {
  return { items, next: null, total: items.length, pageSize: 10 }
}

let pinia: Pinia
let router: Router

const placeholder = defineComponent({ render: () => h('p') })

function createTestRouter(): Router {
  return createRouter({
    history: createMemoryHistory(),
    routes: [
      {
        path: '/settings/server/:serverId',
        name: 'serverSettings',
        component: defineComponent({ render: () => h(RouterView) }),
        children: [
          { path: 'roles', name: 'serverRoles', component: RolesList },
          { path: 'roles/:roleId', name: 'roleSettingsSections', component: placeholder },
          { path: 'roles/:roleId/settings', name: 'roleSettings', component: placeholder },
        ],
      },
    ],
  })
}

// Seeing the roles needs ModifyRoles: the default permissions of these tests
async function mountRolesList(
  permissions: ServerPermissionType[] = [ServerPermissionType.ModifyRoles]
) {
  serverInfoStore().setCurrentServerSettings(server)
  setPermissions(...permissions)
  await router.push('/settings/server/s1/roles')
  await router.isReady()
  const wrapper = mount(defineComponent({ render: () => h(RouterView) }), {
    global: {
      plugins: [pinia, router],
      stubs: { Modal: ModalStub, CreateRoleForm: CreateRoleFormStub },
    },
  })
  await flushPromises()
  return wrapper
}

const rows = (wrapper: VueWrapper) => wrapper.findAll('tbody tr')
const row = (wrapper: VueWrapper, name: string) =>
  rows(wrapper).find((r) => r.find('td').text() === name)!
const editLink = (wrapper: VueWrapper, name: string) =>
  row(wrapper, name)
    .findAll('a')
    .find((a) => a.text() === 'Edit')
const deleteButton = (wrapper: VueWrapper, name: string) =>
  row(wrapper, name)
    .findAll('button')
    .find((b) => b.text() === 'Delete')
const createButton = (wrapper: VueWrapper) =>
  wrapper.findAll('button').find((b) => b.text() === 'Create Role')

// ---------- tests ----------

describe('RolesList.vue', () => {
  beforeEach(() => {
    pinia = createPinia()
    setActivePinia(pinia)
    router = createTestRouter()
    vi.resetAllMocks()
    mocks.ws.tryReconnect.mockResolvedValue(undefined)
    permissionsService.getServerRoles.mockResolvedValue(page(ROLES))
    permissionsService.deleteServerRole.mockResolvedValue(undefined)
  })

  describe('roles table', () => {
    it('requests the roles of the current server sorted by name', async () => {
      await mountRolesList()

      expect(permissionsService.getServerRoles).toHaveBeenCalledExactlyOnceWith(
        { next: null, descending: true, pageSize: 10, sortBy: 'name' },
        's1'
      )
    })

    it('shows a row for each role, the system roles included', async () => {
      const wrapper = await mountRolesList()

      expect(rows(wrapper).map((r) => r.find('td').text())).toEqual([
        'Admin',
        'Member',
        'Mods',
        'VIP',
      ])
    })

    it('links each role to its settings', async () => {
      const wrapper = await mountRolesList()

      expect(editLink(wrapper, 'Mods')!.attributes('href')).toBe('/settings/server/s1/roles/mods')
      expect(editLink(wrapper, 'Admin')!.attributes('href')).toBe('/settings/server/s1/roles/admin')
    })
  })

  describe('delete (DeleteRoles)', () => {
    const DELETE = [ServerPermissionType.ModifyRoles, ServerPermissionType.DeleteRoles]

    it('shows Delete only on the custom roles to a user with DeleteRoles', async () => {
      const wrapper = await mountRolesList(DELETE)

      expect(deleteButton(wrapper, 'Mods')).toBeDefined()
      expect(deleteButton(wrapper, 'VIP')).toBeDefined()
      // Admin and Member cannot be deleted
      expect(deleteButton(wrapper, 'Admin')).toBeUndefined()
      expect(deleteButton(wrapper, 'Member')).toBeUndefined()
    })

    it('does not show Delete to a user without DeleteRoles', async () => {
      const wrapper = await mountRolesList([ServerPermissionType.ModifyRoles])

      ROLES.forEach((r) => expect(deleteButton(wrapper, r.name), r.name).toBeUndefined())
    })

    it.each(
      ALL_PERMISSIONS.filter(
        (p) => p != ServerPermissionType.DeleteRoles && p != ServerPermissionType.ModifyRoles
      ).map((p) => [permissionName(p), p])
    )('does not show Delete with only %s (and ModifyRoles)', async (_, permission) => {
      const wrapper = await mountRolesList([
        ServerPermissionType.ModifyRoles,
        permission as ServerPermissionType,
      ])

      expect(deleteButton(wrapper, 'Mods')).toBeUndefined()
    })

    it('deletes the role of its row and reloads the table', async () => {
      const wrapper = await mountRolesList(DELETE)
      permissionsService.getServerRoles.mockResolvedValueOnce(page(ROLES.slice(0, 3)))

      await deleteButton(wrapper, 'VIP')!.trigger('click')
      await flushPromises()

      expect(permissionsService.deleteServerRole).toHaveBeenCalledExactlyOnceWith('s1', 'vip')
      expect(permissionsService.getServerRoles).toHaveBeenCalledTimes(2)
      expect(rows(wrapper)).toHaveLength(3)
    })

    it('keeps the rows when the role cannot be deleted', async () => {
      permissionsService.deleteServerRole.mockRejectedValueOnce(new Error('403'))
      const wrapper = await mountRolesList(DELETE)

      await deleteButton(wrapper, 'VIP')!.trigger('click')
      await flushPromises()

      expect(permissionsService.getServerRoles).toHaveBeenCalledTimes(1)
      expect(rows(wrapper)).toHaveLength(4)
    })

    it('an admin (all the permissions) can delete the custom roles, not the system ones', async () => {
      const wrapper = await mountRolesList(ALL_PERMISSIONS)

      expect(deleteButton(wrapper, 'Mods')).toBeDefined()
      expect(deleteButton(wrapper, 'Admin')).toBeUndefined()
      expect(deleteButton(wrapper, 'Member')).toBeUndefined()
    })
  })

  describe('create (CreateRoles)', () => {
    it('shows the Create Role button and its modal with CreateRoles', async () => {
      const wrapper = await mountRolesList([
        ServerPermissionType.ModifyRoles,
        ServerPermissionType.CreateRoles,
      ])

      expect(createButton(wrapper)).toBeDefined()
      expect(wrapper.findComponent(ModalStub).props('title')).toBe('Create New Role')
      expect(wrapper.findComponent(CreateRoleFormStub).props('server')).toEqual(server)
    })

    it('does not show the button nor the modal without CreateRoles', async () => {
      const wrapper = await mountRolesList([ServerPermissionType.ModifyRoles])

      expect(createButton(wrapper)).toBeUndefined()
      expect(wrapper.findComponent(ModalStub).exists()).toBe(false)
    })

    it.each(
      ALL_PERMISSIONS.filter(
        (p) => p != ServerPermissionType.CreateRoles && p != ServerPermissionType.ModifyRoles
      ).map((p) => [permissionName(p), p])
    )('does not show the button with only %s (and ModifyRoles)', async (_, permission) => {
      const wrapper = await mountRolesList([
        ServerPermissionType.ModifyRoles,
        permission as ServerPermissionType,
      ])

      expect(createButton(wrapper)).toBeUndefined()
    })

    it('opens the modal when the button is clicked', async () => {
      const wrapper = await mountRolesList(ALL_PERMISSIONS)

      await createButton(wrapper)!.trigger('click')

      expect(modal.open).toHaveBeenCalledTimes(1)
    })

    it('goes to the settings of the new role once it is created', async () => {
      const wrapper = await mountRolesList(ALL_PERMISSIONS)

      wrapper.findComponent(CreateRoleFormStub).vm.$emit('success', role('new-role'))
      await flushPromises()

      expect(router.currentRoute.value.name).toBe('roleSettings')
      expect(router.currentRoute.value.params).toEqual({ serverId: 's1', roleId: 'new-role' })
    })
  })

  describe('permissions that change', () => {
    it('hides Delete and Create Role when the permissions are lost', async () => {
      const wrapper = await mountRolesList(ALL_PERMISSIONS)

      setPermissions(ServerPermissionType.ModifyRoles)
      await flushPromises()

      expect(createButton(wrapper)).toBeUndefined()
      expect(deleteButton(wrapper, 'Mods')).toBeUndefined()
    })
  })
})
