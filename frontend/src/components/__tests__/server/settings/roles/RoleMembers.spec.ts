import { describe, it, expect, vi, beforeEach } from 'vitest'
import { mount, flushPromises, RouterLinkStub, type VueWrapper } from '@vue/test-utils'
import { defineComponent, h } from 'vue'
import { createPinia, setActivePinia, type Pinia } from 'pinia'
import RoleMembers from '@/components/server/settings/roles/RoleMembers.vue'
import { serverInfoStore } from '@/stores/serverInfo'
import {
  ServerPermissionType,
  ServerRoleType,
  type ChatServer,
  type MemberRole,
  type PageResult,
  type ServerRole,
} from '@/types'
import { ALL_PERMISSIONS, permissionName, setPermissions } from '@/test-utils/permissions'

// ---------- mocks ----------

const mocks = vi.hoisted(() => ({
  permissionsService: { getMembersInRole: vi.fn(), removeMemberFromRole: vi.fn() },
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

const AddMemberToRoleStub = defineComponent({
  name: 'AddMemberToRole',
  props: { server: Object, role: Object },
  emits: ['success'],
  setup: () => () => h('div', { class: 'add-member-stub' }),
})

// ---------- helpers ----------

const server = { id: 's1', name: 'My Server' } as ChatServer
const mods: ServerRole = {
  id: 'mods',
  chatServerId: 's1',
  name: 'Mods',
  type: ServerRoleType.Custom,
}

function memberRole(n: number): MemberRole {
  return {
    id: `member-role-${n}`,
    serverRoleId: 'mods',
    serverMemberId: `member-${n}`,
    username: `user-${n}`,
    createdAt: '2026-11-05T10:42:00Z',
  }
}

function page(items: MemberRole[]): PageResult<MemberRole> {
  return { items, next: null, total: items.length, pageSize: 10 }
}

let pinia: Pinia

// Seeing the members needs ModifyRoles; adding and removing them, AssignRoles
async function mountRoleMembers(
  permissions: ServerPermissionType[] = [
    ServerPermissionType.ModifyRoles,
    ServerPermissionType.AssignRoles,
  ]
) {
  serverInfoStore().setCurrentServerSettings(server)
  setPermissions(...permissions)
  const wrapper = mount(RoleMembers, {
    props: { role: mods },
    global: {
      plugins: [pinia],
      stubs: { RouterLink: RouterLinkStub, Modal: ModalStub, AddMemberToRole: AddMemberToRoleStub },
    },
  })
  await flushPromises()
  return wrapper
}

const rows = (wrapper: VueWrapper) => wrapper.findAll('tbody tr')
const removeButtons = (wrapper: VueWrapper) =>
  wrapper.findAll('tbody button').filter((b) => b.text() === 'Remove')
const addButton = (wrapper: VueWrapper) =>
  wrapper.findAll('button').find((b) => b.text() === 'Add Member')

// ---------- tests ----------

describe('RoleMembers.vue', () => {
  beforeEach(() => {
    pinia = createPinia()
    setActivePinia(pinia)
    vi.resetAllMocks()
    mocks.ws.tryReconnect.mockResolvedValue(undefined)
    permissionsService.getMembersInRole.mockResolvedValue(page([memberRole(1), memberRole(2)]))
    permissionsService.removeMemberFromRole.mockResolvedValue(undefined)
  })

  it('requests the members of the role in the current server', async () => {
    const wrapper = await mountRoleMembers()

    expect(permissionsService.getMembersInRole).toHaveBeenCalledExactlyOnceWith('s1', 'mods', {
      next: null,
      descending: true,
      pageSize: 10,
      sortBy: 'username',
    })
    expect(rows(wrapper).map((r) => r.find('.username').text())).toEqual(['user-1', 'user-2'])
  })

  describe('with AssignRoles', () => {
    it('shows Remove on each member and the Add Member button', async () => {
      const wrapper = await mountRoleMembers()

      expect(removeButtons(wrapper)).toHaveLength(2)
      expect(addButton(wrapper)).toBeDefined()
      expect(wrapper.findComponent(AddMemberToRoleStub).props()).toEqual({
        server,
        role: mods,
      })
    })

    it('removes the server member of the row from the role and reloads', async () => {
      const wrapper = await mountRoleMembers()
      permissionsService.getMembersInRole.mockResolvedValueOnce(page([memberRole(1)]))

      await removeButtons(wrapper)[1]!.trigger('click')
      await flushPromises()

      expect(permissionsService.removeMemberFromRole).toHaveBeenCalledExactlyOnceWith(
        's1',
        'mods',
        'member-2'
      )
      expect(rows(wrapper)).toHaveLength(1)
    })

    it('keeps the members when they cannot be removed (e.g. the owner from Admin)', async () => {
      permissionsService.removeMemberFromRole.mockRejectedValueOnce(new Error('400'))
      const wrapper = await mountRoleMembers()

      await removeButtons(wrapper)[0]!.trigger('click')
      await flushPromises()

      expect(permissionsService.getMembersInRole).toHaveBeenCalledTimes(1)
      expect(rows(wrapper)).toHaveLength(2)
    })

    it('opens the modal to add members', async () => {
      const wrapper = await mountRoleMembers()

      await addButton(wrapper)!.trigger('click')

      expect(modal.open).toHaveBeenCalledTimes(1)
    })

    it('closes the modal and reloads the members once one is added', async () => {
      const wrapper = await mountRoleMembers()
      permissionsService.getMembersInRole.mockResolvedValueOnce(
        page([memberRole(1), memberRole(2), memberRole(3)])
      )

      wrapper.findComponent(AddMemberToRoleStub).vm.$emit('success', memberRole(3))
      await flushPromises()

      expect(modal.close).toHaveBeenCalledTimes(1)
      expect(rows(wrapper)).toHaveLength(3)
    })
  })

  describe('without AssignRoles', () => {
    it('a user with only ModifyRoles sees the members, but cannot add or remove them', async () => {
      const wrapper = await mountRoleMembers([ServerPermissionType.ModifyRoles])

      expect(rows(wrapper)).toHaveLength(2)
      expect(removeButtons(wrapper)).toHaveLength(0)
      expect(addButton(wrapper)).toBeUndefined()
      expect(wrapper.findComponent(AddMemberToRoleStub).exists()).toBe(false)
    })

    it.each(
      ALL_PERMISSIONS.filter((p) => p != ServerPermissionType.AssignRoles).map((p) => [
        permissionName(p),
        p,
      ])
    )('a user with only %s cannot add or remove members', async (_, permission) => {
      const wrapper = await mountRoleMembers([permission as ServerPermissionType])

      expect(removeButtons(wrapper)).toHaveLength(0)
      expect(addButton(wrapper)).toBeUndefined()
    })

    it('hides Remove and Add Member when AssignRoles is lost', async () => {
      const wrapper = await mountRoleMembers()

      setPermissions(ServerPermissionType.ModifyRoles)
      await flushPromises()

      expect(removeButtons(wrapper)).toHaveLength(0)
      expect(addButton(wrapper)).toBeUndefined()
    })
  })

  it('an admin (all the permissions) can add and remove members', async () => {
    const wrapper = await mountRoleMembers(ALL_PERMISSIONS)

    expect(removeButtons(wrapper)).toHaveLength(2)
    expect(addButton(wrapper)).toBeDefined()
  })
})
