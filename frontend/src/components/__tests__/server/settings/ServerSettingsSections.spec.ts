import { describe, it, expect, beforeEach } from 'vitest'
import { mount, flushPromises, type VueWrapper } from '@vue/test-utils'
import { defineComponent, h } from 'vue'
import { createMemoryHistory, createRouter, RouterView, type Router } from 'vue-router'
import { createPinia, setActivePinia, type Pinia } from 'pinia'
import ServerSettingsSections from '@/components/server/settings/ServerSettingsSections.vue'
import { ServerPermissionType } from '@/types'
import { ALL_PERMISSIONS, permissionName, setPermissions } from '@/test-utils/permissions'

// ---------- router ----------

const placeholder = defineComponent({ render: () => h('p') })

// Same structure as the server settings routes of the app, with placeholder views
// and without guards
function createTestRouter(): Router {
  return createRouter({
    history: createMemoryHistory(),
    routes: [
      {
        path: '/settings/server/:serverId',
        name: 'serverSettings',
        component: defineComponent({ render: () => h(RouterView) }),
        children: [
          { path: 'profile', name: 'serverProfile', component: placeholder },
          { path: 'emojis', name: 'serverEmojis', component: placeholder },
          { path: 'stickers', name: 'serverStickers', component: placeholder },
          {
            path: 'members',
            name: 'serverMembers',
            component: defineComponent({ render: () => h(RouterView) }),
            children: [
              { path: 'active', name: 'serverActiveMembers', component: placeholder },
              { path: 'invitations', name: 'serverInvitations', component: placeholder },
            ],
          },
          {
            path: 'roles',
            component: defineComponent({ render: () => h(RouterView) }),
            children: [
              { path: '', name: 'serverRoles', component: placeholder },
              { path: ':roleId', name: 'roleSettingsSections', component: placeholder },
            ],
          },
        ],
      },
    ],
  })
}

// ---------- helpers ----------

const SETTINGS = '/settings/server/s1'

// ServerName is replaced: this test only checks that the menu shows it
const ServerNameStub = defineComponent({
  name: 'ServerName',
  render: () => h('div', { class: 'server-name-stub' }),
})

let router: Router
let pinia: Pinia

async function mountAt(path: string) {
  await router.push(path)
  await router.isReady()
  const wrapper = mount(ServerSettingsSections, {
    global: { plugins: [router, pinia], stubs: { ServerName: ServerNameStub } },
  })
  await flushPromises()
  return wrapper
}

const link = (wrapper: VueWrapper, text: string) =>
  wrapper.findAll('a').find((a) => a.text() === text)!
const isHighlighted = (wrapper: VueWrapper, text: string) =>
  link(wrapper, text).classes().includes('background-light')

// ---------- tests ----------

describe('ServerSettingsMenu.vue', () => {
  beforeEach(() => {
    router = createTestRouter()
    pinia = createPinia()
    setActivePinia(pinia)
    // A member without permissions by default
    setPermissions()
  })

  it('shows the server name', async () => {
    const wrapper = await mountAt(SETTINGS)

    expect(wrapper.find('.server-name-stub').exists()).toBe(true)
  })

  it('links to the profile and the members of the same server', async () => {
    const wrapper = await mountAt(SETTINGS)

    expect(link(wrapper, 'Server Profile').attributes('href')).toBe(`${SETTINGS}/profile`)
    expect(link(wrapper, 'Server Members').attributes('href')).toBe(`${SETTINGS}/members`)
  })

  it('does not highlight any link on the settings page itself', async () => {
    const wrapper = await mountAt(SETTINGS)

    expect(isHighlighted(wrapper, 'Server Profile')).toBe(false)
    expect(isHighlighted(wrapper, 'Server Members')).toBe(false)
  })

  it('highlights only the profile link on the profile page', async () => {
    const wrapper = await mountAt(`${SETTINGS}/profile`)

    expect(isHighlighted(wrapper, 'Server Profile')).toBe(true)
    expect(isHighlighted(wrapper, 'Server Members')).toBe(false)
  })

  it.each(['members', 'members/active', 'members/invitations'])(
    'highlights only the members link on %s',
    async (path) => {
      const wrapper = await mountAt(`${SETTINGS}/${path}`)

      expect(isHighlighted(wrapper, 'Server Members')).toBe(true)
      expect(isHighlighted(wrapper, 'Server Profile')).toBe(false)
    }
  )

  it('moves the highlight when navigating', async () => {
    const wrapper = await mountAt(`${SETTINGS}/profile`)

    await router.push(`${SETTINGS}/members/invitations`)
    await flushPromises()

    expect(isHighlighted(wrapper, 'Server Members')).toBe(true)
    expect(isHighlighted(wrapper, 'Server Profile')).toBe(false)
  })

  it('navigates to the page of a link when it is clicked', async () => {
    const wrapper = await mountAt(`${SETTINGS}/profile`)

    await link(wrapper, 'Server Members').trigger('click')
    await flushPromises()

    expect(router.currentRoute.value.name).toBe('serverMembers')
    expect(router.currentRoute.value.params.serverId).toBe('s1')
  })

  describe('permissions', () => {
    const rolesLink = (wrapper: VueWrapper) =>
      wrapper.findAll('a').find((a) => a.text() === 'Roles')
    const emojisLink = (wrapper: VueWrapper) =>
      wrapper.findAll('a').find((a) => a.text() === 'Emojis')
    const stickersLink = (wrapper: VueWrapper) =>
      wrapper.findAll('a').find((a) => a.text() === 'Stickers')

    it('a user without permissions sees the profile and the members, but not the roles', async () => {
      const wrapper = await mountAt(SETTINGS)

      expect(link(wrapper, 'Server Profile').exists()).toBe(true)
      expect(link(wrapper, 'Server Members').exists()).toBe(true)
      expect(rolesLink(wrapper)).toBeUndefined()
      expect(emojisLink(wrapper)).toBeUndefined()
    })

    it('a user with ModifyRoles sees the roles link', async () => {
      setPermissions(ServerPermissionType.ModifyRoles)

      const wrapper = await mountAt(SETTINGS)

      expect(rolesLink(wrapper)!.attributes('href')).toBe(`${SETTINGS}/roles`)
    })

    // Seeing the roles needs ModifyRoles: with the others the page would only get 403
    it.each(
      ALL_PERMISSIONS.filter((p) => p != ServerPermissionType.ModifyRoles).map((p) => [
        permissionName(p),
        p,
      ])
    )('a user with only %s does not see the roles link', async (_, permission) => {
      setPermissions(permission as ServerPermissionType)

      const wrapper = await mountAt(SETTINGS)

      expect(rolesLink(wrapper)).toBeUndefined()
    })

    it('an admin (all the permissions) sees the roles link', async () => {
      setPermissions(...ALL_PERMISSIONS)

      const wrapper = await mountAt(SETTINGS)

      expect(rolesLink(wrapper)).toBeDefined()
    })

    it('highlights only the roles link on the roles pages', async () => {
      setPermissions(ServerPermissionType.ModifyRoles)

      const wrapper = await mountAt(`${SETTINGS}/roles/r1`)

      expect(isHighlighted(wrapper, 'Roles')).toBe(true)
      expect(isHighlighted(wrapper, 'Server Profile')).toBe(false)
      expect(isHighlighted(wrapper, 'Server Members')).toBe(false)
    })

    it('a user with ManageEmojis sees the emojis link', async () => {
      setPermissions(ServerPermissionType.ManageEmojis)

      const wrapper = await mountAt(SETTINGS)

      expect(emojisLink(wrapper)!.attributes('href')).toBe(`${SETTINGS}/emojis`)
    })

    it.each(
      ALL_PERMISSIONS.filter((p) => p != ServerPermissionType.ManageEmojis).map((p) => [
        permissionName(p),
        p,
      ])
    )('a user with only %s does not see the emojis link', async (_, permission) => {
      setPermissions(permission as ServerPermissionType)

      const wrapper = await mountAt(SETTINGS)

      expect(emojisLink(wrapper)).toBeUndefined()
    })

    it('an admin (all the permissions) sees the emojis link', async () => {
      setPermissions(...ALL_PERMISSIONS)

      const wrapper = await mountAt(SETTINGS)

      expect(emojisLink(wrapper)).toBeDefined()
    })

    it('highlights only the emojis link on the emojis page', async () => {
      setPermissions(ServerPermissionType.ManageEmojis, ServerPermissionType.ModifyRoles)

      const wrapper = await mountAt(`${SETTINGS}/emojis`)

      expect(isHighlighted(wrapper, 'Emojis')).toBe(true)
      expect(isHighlighted(wrapper, 'Roles')).toBe(false)
      expect(isHighlighted(wrapper, 'Server Profile')).toBe(false)
    })

    it('hides the emojis link when ManageEmojis is lost', async () => {
      setPermissions(ServerPermissionType.ManageEmojis)
      const wrapper = await mountAt(SETTINGS)

      setPermissions(ServerPermissionType.SendMessages)
      await flushPromises()

      expect(emojisLink(wrapper)).toBeUndefined()
    })

    it('a user with ManageStickers sees the stickers link', async () => {
      setPermissions(ServerPermissionType.ManageStickers)

      const wrapper = await mountAt(SETTINGS)

      expect(stickersLink(wrapper)!.attributes('href')).toBe(`${SETTINGS}/stickers`)
    })

    it.each(
      ALL_PERMISSIONS.filter((p) => p != ServerPermissionType.ManageStickers).map((p) => [
        permissionName(p),
        p,
      ])
    )('a user with only %s does not see the stickers link', async (_, permission) => {
      setPermissions(permission as ServerPermissionType)

      const wrapper = await mountAt(SETTINGS)

      expect(stickersLink(wrapper)).toBeUndefined()
    })

    it('an admin (all the permissions) sees the stickers link', async () => {
      setPermissions(...ALL_PERMISSIONS)

      const wrapper = await mountAt(SETTINGS)

      expect(stickersLink(wrapper)).toBeDefined()
    })

    it('highlights only the stickers link on the stickers page', async () => {
      setPermissions(ServerPermissionType.ManageStickers, ServerPermissionType.ManageEmojis)

      const wrapper = await mountAt(`${SETTINGS}/stickers`)

      expect(isHighlighted(wrapper, 'Stickers')).toBe(true)
      expect(isHighlighted(wrapper, 'Emojis')).toBe(false)
      expect(isHighlighted(wrapper, 'Server Profile')).toBe(false)
    })

    it('hides the stickers link when ManageStickers is lost', async () => {
      setPermissions(ServerPermissionType.ManageStickers)
      const wrapper = await mountAt(SETTINGS)

      setPermissions(ServerPermissionType.SendMessages)
      await flushPromises()

      expect(stickersLink(wrapper)).toBeUndefined()
    })

    it('hides the roles link when ModifyRoles is lost', async () => {
      setPermissions(ServerPermissionType.ModifyRoles)
      const wrapper = await mountAt(SETTINGS)

      setPermissions(ServerPermissionType.CreateRoles)
      await flushPromises()

      expect(rolesLink(wrapper)).toBeUndefined()
    })
  })
})
