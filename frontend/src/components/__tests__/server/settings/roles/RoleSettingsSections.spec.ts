import { describe, it, expect, vi, beforeEach } from 'vitest'
import { mount, flushPromises, type VueWrapper } from '@vue/test-utils'
import { defineComponent, h } from 'vue'
import { createPinia, setActivePinia, type Pinia } from 'pinia'
import { createMemoryHistory, createRouter, RouterView, type Router } from 'vue-router'
import RoleSettingsSections from '@/components/server/settings/roles/RoleSettingsSections.vue'
import { serverInfoStore } from '@/stores/serverInfo'
import { ServerPermissionType, ServerRoleType, type ChatServer, type ServerRole } from '@/types'
import { ALL_PERMISSIONS, permissionName, setPermissions } from '@/test-utils/permissions'

// ---------- mocks ----------

const permissionsService = vi.hoisted(() => ({ getServerRole: vi.fn() }))
vi.mock('@/services/permissions/PermissionsService', () => ({ default: permissionsService }))

// ---------- router ----------

// Child view that shows the role it gets through v-model:role
const RoleView = (name: string) =>
  defineComponent({
    name,
    props: { role: Object },
    render() {
      return h('p', { class: 'child-view' }, `${name}:${(this.role as ServerRole)?.name}`)
    },
  })

function createTestRouter(): Router {
  return createRouter({
    history: createMemoryHistory(),
    routes: [
      {
        path: '/settings/server/:serverId',
        name: 'serverSettings',
        component: defineComponent({ render: () => h(RouterView) }),
        children: [
          { path: 'roles', name: 'serverRoles', component: RoleView('ServerRoles') },
          {
            path: 'roles/:roleId',
            name: 'roleSettingsSections',
            component: RoleSettingsSections,
            children: [
              { path: 'settings', name: 'roleSettings', component: RoleView('RoleSettings') },
              {
                path: 'permissions',
                name: 'rolePermissions',
                component: RoleView('RolePermissions'),
              },
              { path: 'roleMembers', name: 'roleMembers', component: RoleView('RoleMembers') },
            ],
          },
        ],
      },
    ],
  })
}

// ---------- helpers ----------

const server = { id: 's1', name: 'My Server' } as ChatServer
const ROLE = '/settings/server/s1/roles/mods'
const mods: ServerRole = {
  id: 'mods',
  chatServerId: 's1',
  name: 'Mods',
  type: ServerRoleType.Custom,
}

let pinia: Pinia
let router: Router

async function mountAt(
  path: string,
  permissions: ServerPermissionType[] = [ServerPermissionType.ModifyRoles]
) {
  serverInfoStore().setCurrentServerSettings(server)
  setPermissions(...permissions)
  await router.push(path)
  await router.isReady()
  const wrapper = mount(defineComponent({ render: () => h(RouterView) }), {
    global: { plugins: [pinia, router] },
  })
  await flushPromises()
  return wrapper
}

const sectionLinks = (wrapper: VueWrapper) =>
  wrapper
    .findAll('a')
    .map((a) => a.text())
    .filter((t) => ['Role Settings', 'Permissions', 'Role Members'].includes(t))

// ---------- tests ----------

describe('RoleSettingsSections.vue', () => {
  beforeEach(() => {
    pinia = createPinia()
    setActivePinia(pinia)
    router = createTestRouter()
    vi.resetAllMocks()
    permissionsService.getServerRole.mockResolvedValue(mods)
  })

  it('loads the role of the route in the current server', async () => {
    const wrapper = await mountAt(ROLE)

    expect(permissionsService.getServerRole).toHaveBeenCalledExactlyOnceWith('s1', 'mods')
    const titles = wrapper.findAll('h2').map((h2) => h2.text())
    expect(titles).toEqual(['Server: My Server', 'Role: Mods'])
  })

  it('links back to the list of roles of the server', async () => {
    const wrapper = await mountAt(ROLE)

    const back = wrapper.findAll('a').find((a) => a.text().includes('Role: Mods'))!
    expect(back.attributes('href')).toBe('/settings/server/s1/roles')
  })

  it('gives the role to the child view', async () => {
    const wrapper = await mountAt(`${ROLE}/permissions`)

    expect(wrapper.find('.child-view').text()).toBe('RolePermissions:Mods')
  })

  it('loads the new role when the role of the route changes', async () => {
    const wrapper = await mountAt(`${ROLE}/settings`)
    permissionsService.getServerRole.mockResolvedValueOnce({ ...mods, id: 'vip', name: 'VIP' })

    await router.push('/settings/server/s1/roles/vip/settings')
    await flushPromises()

    expect(permissionsService.getServerRole).toHaveBeenLastCalledWith('s1', 'vip')
    expect(wrapper.find('.child-view').text()).toBe('RoleSettings:VIP')
  })

  describe('permissions', () => {
    it('shows the three sections to a user with ModifyRoles', async () => {
      const wrapper = await mountAt(ROLE)

      expect(sectionLinks(wrapper)).toEqual(['Role Settings', 'Permissions', 'Role Members'])
    })

    it('shows the three sections to an admin (all the permissions)', async () => {
      const wrapper = await mountAt(ROLE, ALL_PERMISSIONS)

      expect(sectionLinks(wrapper)).toEqual(['Role Settings', 'Permissions', 'Role Members'])
    })

    it('shows no section without permissions', async () => {
      const wrapper = await mountAt(ROLE, [])

      expect(sectionLinks(wrapper)).toEqual([])
    })

    it.each(
      ALL_PERMISSIONS.filter((p) => p != ServerPermissionType.ModifyRoles).map((p) => [
        permissionName(p),
        p,
      ])
    )('shows no section with only %s', async (_, permission) => {
      const wrapper = await mountAt(ROLE, [permission as ServerPermissionType])

      expect(sectionLinks(wrapper)).toEqual([])
    })
  })
})
