import { type Page } from '@playwright/test'
import { expect } from '../fixtures.js'
import {
  channelUrl,
  conversationIdOf,
  gotoAndWaitForData,
  gotoConversation,
  tableRow,
  uniqueName,
  type Channel,
  type Server,
} from '../chat/server/Common.js'

// Same values as ServerPermissionType (src/types/permissions.ts)
export const Permission = {
  SendMessages: 10,
  ModifyServer: 20,
  AddMembers: 30,
  KickMembers: 40,
  CreateChannels: 50,
  UpdateChannels: 60,
  DeleteChannels: 70,
  CreateRoles: 80,
  ModifyRoles: 90,
  AssignRoles: 100,
  DeleteRoles: 110,
  ManageEmojis: 120,
  ManageStickers: 130,
} as const

export type PermissionName = keyof typeof Permission
export const ALL_PERMISSIONS = Object.keys(Permission) as PermissionName[]

// Same values as ServerRoleType
export const RoleType = { Custom: 10, Default: 20, Admin: 30 } as const

export type Role = { id: string; chatServerId: string; name: string; type: number }

export const settingsUrl = (server: Server) => `/settings/server/${server.id}`
export const rolesUrl = (server: Server) => `${settingsUrl(server)}/roles`
export const roleUrl = (server: Server, roleId: string, section = '') =>
  `${rolesUrl(server)}/${roleId}${section ? `/${section}` : ''}`

const isApi = (url: string, path: string) => url.includes(`/api/v1/chatServers/${path}`)
// Exact path, ignoring the query: `${server.id}/roles` must not match the routes of one role
const isApiPath = (url: string, path: string) =>
  new URL(url).pathname.toLowerCase() === `/api/v1/chatServers/${path}`.toLowerCase()

/** Opens the roles page and returns the roles of the server (needs ModifyRoles) */
export async function getServerRoles(page: Page, server: Server): Promise<Role[]> {
  const response = page.waitForResponse(
    (res) => isApiPath(res.url(), `${server.id}/roles`) && res.request().method() === 'GET'
  )
  await page.goto(rolesUrl(server))
  const res = await response
  expect(res.status()).toBe(200)
  return (await res.json()).items
}

export async function getRoleByType(page: Page, server: Server, type: number): Promise<Role> {
  const role = (await getServerRoles(page, server)).find((r) => r.type == type)
  expect(role, `Role of type ${type}`).toBeTruthy()
  return role!
}

/** Creates a role from the roles page (needs CreateRoles and ModifyRoles) */
export async function createRole(
  page: Page,
  server: Server,
  name = uniqueName('role')
): Promise<Role> {
  await gotoAndWaitForData(page, rolesUrl(server))
  await page.getByRole('button', { name: 'Create Role', exact: true }).click()
  await expect(page.locator('.modal')).toBeVisible()
  await expect(page.locator('.modal-title')).toContainText('Create New Role')

  const response = page.waitForResponse(
    (res) => isApiPath(res.url(), `${server.id}/roles`) && res.request().method() === 'POST'
  )
  await page.locator('#create-role-form').getByLabel('Role Name').fill(name)
  await page.locator('.modal').getByRole('button', { name: 'Create Role', exact: true }).click()

  const res = await response
  expect(res.status()).toBe(200)
  const role = await res.json()
  expect(role.name).toBe(name)
  // The app opens the settings of the new role
  await expect(page).toHaveURL(new RegExp(`/roles/${role.id}/settings`))
  return role
}

/** Opens the permissions of a role and waits until they are loaded */
export async function openRolePermissions(page: Page, server: Server, roleId: string) {
  const loaded = page.waitForResponse(
    (res) =>
      isApi(res.url(), `${server.id}/roles/${roleId}/permissions`) &&
      res.request().method() === 'GET'
  )
  await page.goto(roleUrl(server, roleId, 'permissions'))
  await loaded
  await page.waitForLoadState('networkidle')
}

export const permissionSwitch = (page: Page, permission: PermissionName) =>
  page.locator(`#permission-${Permission[permission]}`)

/**
 * Turns a permission switch on or off. The checkbox has width and height 0 (the slider is
 * drawn instead), so Playwright cannot click it, not even with force: the label is clicked.
 * Disabled switches (permissions the user does not have) are left as they are
 */
export async function setPermissionSwitch(
  page: Page,
  permission: PermissionName,
  checked: boolean
): Promise<void> {
  const toggle = permissionSwitch(page, permission)
  if (!(await toggle.isEnabled())) return
  if ((await toggle.isChecked()) != checked) {
    await page.locator(`label[for="permission-${Permission[permission]}"]`).click()
  }
  await expect(toggle).toBeChecked({ checked })
}

/** Leaves the role with exactly these permissions (needs ModifyRoles and the permissions) */
export async function setRolePermissions(
  page: Page,
  server: Server,
  roleId: string,
  permissions: PermissionName[]
): Promise<void> {
  await openRolePermissions(page, server, roleId)

  for (const permission of ALL_PERMISSIONS) {
    await setPermissionSwitch(page, permission, permissions.includes(permission))
  }

  const saved = page.waitForResponse(
    (res) =>
      isApi(res.url(), `${server.id}/roles/${roleId}/permissions`) &&
      res.request().method() === 'POST'
  )
  await page.getByRole('button', { name: 'Save Changes', exact: true }).click()
  expect((await saved).status()).toBe(200)
  await page.waitForLoadState('networkidle')
}

/** Adds a member to a role from Role Members (needs ModifyRoles and AssignRoles) */
export async function addMemberToRole(
  page: Page,
  server: Server,
  roleId: string,
  username: string
): Promise<void> {
  await gotoAndWaitForData(page, roleUrl(server, roleId, 'roleMembers'))
  await page.getByRole('button', { name: 'Add Member', exact: true }).click()
  await expect(page.locator('.modal')).toBeVisible()

  const row = page.locator('.modal tbody tr').filter({ hasText: username })
  await expect(row).toHaveCount(1)
  const added = page.waitForResponse(
    (res) =>
      isApi(res.url(), `${server.id}/roles/${roleId}/members/`) && res.request().method() === 'PUT'
  )
  await row.getByRole('button', { name: 'Add', exact: true }).click()
  expect((await added).status()).toBe(200)
  await expect(tableRow(page, username)).toHaveCount(1)
}

/** Removes a member from a role from Role Members (needs ModifyRoles and AssignRoles) */
export async function removeMemberFromRole(
  page: Page,
  server: Server,
  roleId: string,
  username: string
): Promise<void> {
  await gotoAndWaitForData(page, roleUrl(server, roleId, 'roleMembers'))
  const row = tableRow(page, username)
  await expect(row).toHaveCount(1)

  const removed = page.waitForResponse(
    (res) =>
      isApi(res.url(), `${server.id}/roles/${roleId}/members/`) &&
      res.request().method() === 'DELETE'
  )
  await row.getByRole('button', { name: 'Remove', exact: true }).click()
  expect((await removed).status()).toBe(200)
  await expect(tableRow(page, username)).toHaveCount(0)
}

/**
 * The owner leaves the member with only these permissions in the server: takes them out of
 * the Member role (SendMessages) and, if there are permissions, gives them a new role with them.
 * Returns the new role, if any
 */
export async function giveOnlyPermissions(
  owner: Page,
  server: Server,
  username: string,
  permissions: PermissionName[]
): Promise<Role | undefined> {
  const memberRole = await getRoleByType(owner, server, RoleType.Default)
  await removeMemberFromRole(owner, server, memberRole.id, username)

  if (permissions.length == 0) return undefined

  const role = await createRole(owner, server)
  await setRolePermissions(owner, server, role.id, permissions)
  await addMemberToRole(owner, server, role.id, username)
  return role
}

/** Opens the channel and waits for the websocket subscription */
export async function openChannel(page: Page, channel: Channel): Promise<void> {
  await gotoConversation(page, channelUrl(channel), conversationIdOf(channel))
  await expect(page.locator('.chat-info')).toContainText(channel.name)
}

// What a user can see in a server, depending on their permissions
export type VisibleActions = {
  sendMessages: boolean
  invite: boolean
  createChannel: boolean
  editChannel: boolean
  roles: boolean
  emojis: boolean
  stickers: boolean
  invitations: boolean
  editServerProfile: boolean
}

export const NO_ACTIONS: VisibleActions = {
  sendMessages: false,
  invite: false,
  createChannel: false,
  editChannel: false,
  roles: false,
  emojis: false,
  stickers: false,
  invitations: false,
  editServerProfile: false,
}

export const ALL_ACTIONS: VisibleActions = {
  sendMessages: true,
  invite: true,
  createChannel: true,
  editChannel: true,
  roles: true,
  emojis: true,
  stickers: true,
  invitations: true,
  editServerProfile: true,
}

/** Checks the actions shown in the channel and in the settings of the server */
export async function expectVisibleActions(
  page: Page,
  server: Server,
  channel: Channel,
  expected: VisibleActions
): Promise<void> {
  await openChannel(page, channel)
  await page.waitForLoadState('networkidle')

  const visible = async (locator: ReturnType<Page['locator']>, shown: boolean, what: string) =>
    shown ? await expect(locator, what).toBeVisible() : await expect(locator, what).toHaveCount(0)

  // The messages are always shown: everyone can read
  await expect(page.locator('#messages-list')).toBeVisible()
  await visible(page.locator('#message-input'), expected.sendMessages, 'message bar')
  await visible(page.locator('.inviteMemberBtn'), expected.invite, 'invite button')
  await visible(
    page.getByRole('button', { name: 'Create channel', exact: true }),
    expected.createChannel,
    'create channel button'
  )
  await visible(
    page.getByRole('button', { name: `Edit channel ${channel.name}`, exact: true }),
    expected.editChannel,
    'edit channel button'
  )

  await gotoAndWaitForData(page, settingsUrl(server))
  // Everyone can open the profile and the members of the server
  await expect(page.getByRole('link', { name: 'Server Profile', exact: true })).toBeVisible()
  await expect(page.getByRole('link', { name: 'Server Members', exact: true })).toBeVisible()
  await visible(
    page.getByRole('link', { name: 'Roles', exact: true }),
    expected.roles,
    'roles link'
  )
  await visible(
    page.getByRole('link', { name: 'Emojis', exact: true }),
    expected.emojis,
    'emojis link'
  )
  await visible(
    page.getByRole('link', { name: 'Stickers', exact: true }),
    expected.stickers,
    'stickers link'
  )

  // Everyone sees the profile of the server, only ModifyServer can change it
  await gotoAndWaitForData(page, `${settingsUrl(server)}/profile`)
  await expect(page.getByText(/^Server Name:( \*)?$/)).toBeVisible()
  await visible(
    page.locator('#server-profile-form'),
    expected.editServerProfile,
    'server profile form'
  )

  await gotoAndWaitForData(page, `${settingsUrl(server)}/members`)
  await expect(page.getByRole('link', { name: 'Active Members', exact: true })).toBeVisible()
  await visible(
    page.getByRole('link', { name: 'Server Invitations', exact: true }),
    expected.invitations,
    'server invitations link'
  )
}
