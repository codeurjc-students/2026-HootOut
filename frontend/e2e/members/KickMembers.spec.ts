import { type Page, type Response } from '@playwright/test'
import { test, expect } from '../fixtures.js'
import {
  acceptInvitation,
  createTestServer,
  gotoAndWaitForData,
  inviteUserToServer,
  tableRow,
  type Server,
} from '../chat/server/Common.js'
import {
  giveOnlyPermissions,
  getRoleByType,
  addMemberToRole,
  RoleType,
} from '../permissions/Common.js'

// Each test registers its own users (a kick cannot be undone for the shared users of the worker)
// and makes several round trips: more time than the default
test.describe.configure({ timeout: 90_000 })

const activeMembersUrl = (server: Server) => `/settings/server/${server.id}/members/active`

const kickButton = (page: Page, username: string) =>
  tableRow(page, username).getByRole('button', { name: 'Kick', exact: true })

const isKickRequest = (res: Response, server: Server) =>
  res.url().includes(`/api/v1/chatServers/${server.id}/members/`) &&
  res.request().method() === 'DELETE'

async function createServerWithMembers(owner: Page, members: { page: Page; username: string }[]) {
  await owner.goto('/chat')
  const server = await createTestServer(owner)
  for (const member of members) {
    await inviteUserToServer(owner, server, member.username)
    await acceptInvitation(member.page, server)
  }
  return server
}

/** Opens the active members and clicks Kick on the row. Returns the response of the kick */
async function kick(page: Page, server: Server, username: string): Promise<Response> {
  await gotoAndWaitForData(page, activeMembersUrl(server))
  await expect(tableRow(page, username)).toHaveCount(1)
  const kicked = page.waitForResponse((res) => isKickRequest(res, server))
  await kickButton(page, username).click()
  return await kicked
}

/** The servers of the user, as the chat loads them */
async function joinedServerIds(page: Page): Promise<string[]> {
  const joined = page.waitForResponse(
    (res) => res.url().includes('/api/v1/chatServers/joined') && res.request().method() === 'GET'
  )
  await page.goto('/chat')
  const res = await joined
  expect(res.status()).toBe(200)
  return (await res.json()).items.map((s: Server) => s.id)
}

test.describe('kick members from the active members', () => {
  test('the owner sees Kick on every other member, but not on itself', async ({ createUser }) => {
    const owner = await createUser()
    const member = await createUser()
    const server = await createServerWithMembers(owner.page, [
      { page: member.page, username: member.account.username },
    ])

    await gotoAndWaitForData(owner.page, activeMembersUrl(server))

    await expect(owner.page.locator('th').filter({ hasText: 'Actions' })).toHaveCount(1)
    await expect(kickButton(owner.page, member.account.username)).toBeVisible()
    await expect(tableRow(owner.page, owner.account.username)).toHaveCount(1)
    await expect(kickButton(owner.page, owner.account.username)).toHaveCount(0)
  })

  test('a default member sees neither the Actions column nor the Kick buttons', async ({
    createUser,
  }) => {
    const owner = await createUser()
    const member = await createUser()
    const other = await createUser()
    const server = await createServerWithMembers(owner.page, [
      { page: member.page, username: member.account.username },
      { page: other.page, username: other.account.username },
    ])

    await gotoAndWaitForData(member.page, activeMembersUrl(server))

    await expect(tableRow(member.page, other.account.username)).toHaveCount(1)
    await expect(member.page.locator('th').filter({ hasText: 'Actions' })).toHaveCount(0)
    await expect(member.page.getByRole('button', { name: 'Kick', exact: true })).toHaveCount(0)
  })

  test('the owner kicks a member: it leaves the table and loses the server', async ({
    createUser,
  }) => {
    const owner = await createUser()
    const member = await createUser()
    const server = await createServerWithMembers(owner.page, [
      { page: member.page, username: member.account.username },
    ])
    expect(await joinedServerIds(member.page)).toContain(server.id)

    const response = await kick(owner.page, server, member.account.username)

    expect(response.status()).toBe(200)
    await expect(tableRow(owner.page, member.account.username)).toHaveCount(0)
    await expect(tableRow(owner.page, owner.account.username)).toHaveCount(1)

    // Still gone after reloading
    await gotoAndWaitForData(owner.page, activeMembersUrl(server))
    await expect(tableRow(owner.page, owner.account.username)).toHaveCount(1)
    await expect(tableRow(owner.page, member.account.username)).toHaveCount(0)

    // The kicked user no longer has the server and cannot open it
    expect(await joinedServerIds(member.page)).not.toContain(server.id)
    const serverInfo = member.page.waitForResponse(
      (res) =>
        res.url().toLowerCase().endsWith(`/api/v1/chatservers/${server.id}`) &&
        res.request().method() === 'GET'
    )
    await member.page.goto(`/chat/server/${server.id}`)
    expect((await serverInfo).status()).toBe(400)
  })

  test('a kicked user can be invited again and joins with the default role', async ({
    createUser,
  }) => {
    const owner = await createUser()
    const member = await createUser()
    const server = await createServerWithMembers(owner.page, [
      { page: member.page, username: member.account.username },
    ])

    expect((await kick(owner.page, server, member.account.username)).status()).toBe(200)

    await owner.page.goto(`/chat/server/${server.id}`)
    await inviteUserToServer(owner.page, server, member.account.username)
    await acceptInvitation(member.page, server)

    expect(await joinedServerIds(member.page)).toContain(server.id)
    await gotoAndWaitForData(owner.page, activeMembersUrl(server))
    await expect(tableRow(owner.page, member.account.username)).toHaveCount(1)
    await expect(kickButton(owner.page, member.account.username)).toBeVisible()
  })

  test('a member with Kick Members kicks a member, but not the owner nor an Admin', async ({
    createUser,
  }) => {
    const owner = await createUser()
    const moderator = await createUser()
    const target = await createUser()
    const admin = await createUser()
    const server = await createServerWithMembers(owner.page, [
      { page: moderator.page, username: moderator.account.username },
      { page: target.page, username: target.account.username },
      { page: admin.page, username: admin.account.username },
    ])
    await giveOnlyPermissions(owner.page, server, moderator.account.username, [
      'SendMessages',
      'KickMembers',
    ])
    const adminRole = await getRoleByType(owner.page, server, RoleType.Admin)
    await addMemberToRole(owner.page, server, adminRole.id, admin.account.username)

    // The buttons are shown, the backend decides
    expect((await kick(moderator.page, server, owner.account.username)).status()).toBe(400)
    await expect(tableRow(moderator.page, owner.account.username)).toHaveCount(1)

    expect((await kick(moderator.page, server, admin.account.username)).status()).toBe(403)
    await expect(tableRow(moderator.page, admin.account.username)).toHaveCount(1)

    expect((await kick(moderator.page, server, target.account.username)).status()).toBe(200)
    await expect(tableRow(moderator.page, target.account.username)).toHaveCount(0)

    await gotoAndWaitForData(owner.page, activeMembersUrl(server))
    await expect(tableRow(owner.page, moderator.account.username)).toHaveCount(1)
    await expect(tableRow(owner.page, admin.account.username)).toHaveCount(1)
    await expect(tableRow(owner.page, target.account.username)).toHaveCount(0)
  })
})
