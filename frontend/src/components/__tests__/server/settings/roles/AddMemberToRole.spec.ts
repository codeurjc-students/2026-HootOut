import { describe, it, expect, vi, beforeEach } from 'vitest'
import { mount, flushPromises, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia, type Pinia } from 'pinia'
import AddMemberToRole from '@/components/server/settings/roles/AddMemberToRole.vue'
import { serverInfoStore } from '@/stores/serverInfo'
import {
  ServerRoleType,
  type ChatServer,
  type PageResult,
  type ServerMember,
  type ServerRole,
} from '@/types'

const permissionsService = vi.hoisted(() => ({
  getMembersNotInRole: vi.fn(),
  addMemberToRole: vi.fn(),
}))
vi.mock('@/services/permissions/PermissionsService', () => ({ default: permissionsService }))

const server = { id: 's1', name: 'My Server' } as ChatServer
const mods: ServerRole = {
  id: 'mods',
  chatServerId: 's1',
  name: 'Mods',
  type: ServerRoleType.Custom,
}

function member(n: number): ServerMember {
  return { id: `member-${n}`, userId: `user-id-${n}`, username: `user-${n}` } as ServerMember
}

function page(items: ServerMember[]): PageResult<ServerMember> {
  return { items, next: null, total: items.length, pageSize: 10 }
}

let pinia: Pinia

async function mountAddMember() {
  serverInfoStore().setCurrentServerSettings(server)
  const wrapper = mount(AddMemberToRole, {
    props: { role: mods },
    global: { plugins: [pinia] },
  })
  await flushPromises()
  return wrapper
}

const addButtons = (wrapper: VueWrapper) =>
  wrapper.findAll('tbody button').filter((b) => b.text() === 'Add')

describe('AddMemberToRole.vue', () => {
  beforeEach(() => {
    pinia = createPinia()
    setActivePinia(pinia)
    vi.resetAllMocks()
    permissionsService.getMembersNotInRole.mockResolvedValue(page([member(1), member(2)]))
  })

  it('lists the members of the server that are not in the role', async () => {
    const wrapper = await mountAddMember()

    expect(permissionsService.getMembersNotInRole).toHaveBeenCalledExactlyOnceWith('s1', 'mods', {
      next: null,
      descending: true,
      pageSize: 10,
      sortBy: 'username',
    })
    expect(wrapper.findAll('tbody tr').map((r) => r.find('.username').text())).toEqual([
      'user-1',
      'user-2',
    ])
  })

  it('adds the server member of the row to the role and emits success', async () => {
    const added = { id: 'mr', serverRoleId: 'mods', serverMemberId: 'member-2' }
    permissionsService.addMemberToRole.mockResolvedValueOnce(added)
    const wrapper = await mountAddMember()

    await addButtons(wrapper)[1]!.trigger('click')
    await flushPromises()

    expect(permissionsService.addMemberToRole).toHaveBeenCalledExactlyOnceWith(
      { serverMemberId: 'member-2' },
      's1',
      'mods'
    )
    expect(wrapper.emitted('success')).toEqual([[added]])
  })
})
