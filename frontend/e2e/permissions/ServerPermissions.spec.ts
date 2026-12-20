import { test, expect } from '../fixtures.js'
import {
  ACK_TIMEOUT,
  channelUrl,
  createChannel,
  createTestServer,
  gotoAndWaitForData,
  inviteUserToServer,
  acceptInvitation,
  sendMessage,
  setupChannelWithTwoUsers,
  submitInvitation,
  tableRow,
  uniqueName,
} from '../chat/server/Common.js'
import {
  ALL_ACTIONS,
  ALL_PERMISSIONS,
  NO_ACTIONS,
  RoleType,
  addMemberToRole,
  createRole,
  expectVisibleActions,
  getRoleByType,
  getServerRoles,
  giveOnlyPermissions,
  openChannel,
  openRolePermissions,
  permissionSwitch,
  removeMemberFromRole,
  roleUrl,
  rolesUrl,
  setRolePermissions,
} from './Common.js'
import {
  chooseServerPicture,
  nameInput as profileNameInput,
  openServerProfile,
  profileForm,
  serverButton,
  submitServerProfile,
} from '../serverProfile/Common.js'
import {
  emojiNames,
  openServerEmojis,
  openUploadButton,
  renameEmoji,
  uploadEmoji,
} from '../emojis/Common.js'
import {
  openServerStickers,
  openUploadButton as openStickerUploadButton,
  renameSticker,
  stickerNames,
  uploadSticker,
} from '../stickers/Common.js'

// Each test creates its own server: user1 (page) is the owner and user2 (secondPage) a member.
// The setup goes through the UI of the owner, so these tests also cover the roles pages
test.describe.configure({ mode: 'parallel' })
test.describe('server owner (admin)', () => {
  test('sees every action of the server', async ({ page: owner, secondPage, secondAccount }) => {
    const { server, channel } = await setupChannelWithTwoUsers(
      owner,
      secondPage,
      secondAccount.username
    )

    await expectVisibleActions(owner, server, channel, ALL_ACTIONS)
  })

  test('is in the Admin role, which cannot be renamed, deleted or changed', async ({
    page: owner,
    workerAccount,
  }) => {
    await owner.goto('/chat')
    const server = await createTestServer(owner)

    const roles = await getServerRoles(owner, server)
    expect(roles.map((r) => r.type).sort()).toEqual([RoleType.Default, RoleType.Admin])
    const admin = roles.find((r) => r.type == RoleType.Admin)!

    // No Delete on the system roles of the list
    for (const role of roles) {
      await expect(tableRow(owner, role.name).getByRole('button', { name: 'Delete' })).toHaveCount(
        0
      )
    }

    await gotoAndWaitForData(owner, roleUrl(server, admin.id, 'settings'))
    await expect(owner.locator('#update-role-name')).toHaveCount(0)
    await expect(owner.getByRole('button', { name: 'Delete Role' })).toHaveCount(0)

    await openRolePermissions(owner, server, admin.id)
    for (const permission of ALL_PERMISSIONS) {
      await expect(permissionSwitch(owner, permission)).toBeChecked()
      await expect(permissionSwitch(owner, permission)).toBeDisabled()
    }
    await expect(owner.getByRole('button', { name: 'Save Changes' })).toHaveCount(0)

    await gotoAndWaitForData(owner, roleUrl(server, admin.id, 'roleMembers'))
    await expect(tableRow(owner, workerAccount.username)).toHaveCount(1)
  })

  test('cannot be removed from the Admin role', async ({ page: owner, workerAccount }) => {
    await owner.goto('/chat')
    const server = await createTestServer(owner)
    const admin = await getRoleByType(owner, server, RoleType.Admin)

    await gotoAndWaitForData(owner, roleUrl(server, admin.id, 'roleMembers'))
    const removed = owner.waitForResponse(
      (res) =>
        res.url().includes(`/roles/${admin.id}/members/`) && res.request().method() === 'DELETE'
    )
    await tableRow(owner, workerAccount.username).getByRole('button', { name: 'Remove' }).click()

    expect((await removed).status()).toBe(400)
    await gotoAndWaitForData(owner, roleUrl(server, admin.id, 'roleMembers'))
    await expect(tableRow(owner, workerAccount.username)).toHaveCount(1)
  })
})

test.describe('default member', () => {
  test('a new member only gets the Member role: can send messages and nothing else', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const { server, channel } = await setupChannelWithTwoUsers(
      owner,
      member,
      secondAccount.username
    )

    await expectVisibleActions(member, server, channel, { ...NO_ACTIONS, sendMessages: true })

    await openChannel(owner, channel)
    await openChannel(member, channel)
    const text = uniqueName('hello')
    await sendMessage(member, text)
    await expect(owner.locator('.chat-message').filter({ hasText: text })).toBeVisible({
      timeout: ACK_TIMEOUT,
    })
  })

  test('a member cannot open the roles page by its url', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const { server } = await setupChannelWithTwoUsers(owner, member, secondAccount.username)

    const rolesRequest = member.waitForResponse((res) =>
      new URL(res.url()).pathname.endsWith(`/chatServers/${server.id}/roles`)
    )
    await member.goto(rolesUrl(server))

    expect((await rolesRequest).status()).toBe(403)
    await expect(member.locator('tbody tr')).toHaveCount(0)
    await expect(member.getByRole('button', { name: 'Create Role' })).toHaveCount(0)
  })
})

test.describe('member without permissions', () => {
  test('cannot do anything, but can read and receive messages', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const { server, channel } = await setupChannelWithTwoUsers(
      owner,
      member,
      secondAccount.username
    )
    await giveOnlyPermissions(owner, server, secondAccount.username, [])

    await expectVisibleActions(member, server, channel, NO_ACTIONS)

    // Receives in real time the messages of the others
    await openChannel(owner, channel)
    await openChannel(member, channel)
    const text = uniqueName('to-everyone')
    await sendMessage(owner, text)
    await expect(member.locator('.chat-message').filter({ hasText: text })).toBeVisible({
      timeout: ACK_TIMEOUT,
    })

    // And sees them in the history
    await openChannel(member, channel)
    await expect(member.locator('.chat-message').filter({ hasText: text })).toBeVisible()
  })

  test('gets SendMessages back when they are added again to the Member role', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const { server, channel } = await setupChannelWithTwoUsers(
      owner,
      member,
      secondAccount.username
    )
    await giveOnlyPermissions(owner, server, secondAccount.username, [])
    await openChannel(member, channel)
    await expect(member.locator('#message-input')).toHaveCount(0)

    const memberRole = await getRoleByType(owner, server, RoleType.Default)
    await addMemberToRole(owner, server, memberRole.id, secondAccount.username)

    // The permissions are loaded when the server is opened
    await openChannel(member, channel)
    await expect(member.locator('#message-input')).toBeVisible()
  })

  test('all the members lose SendMessages when it is removed from the Member role, but not the owner', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const { server, channel } = await setupChannelWithTwoUsers(
      owner,
      member,
      secondAccount.username
    )
    const memberRole = await getRoleByType(owner, server, RoleType.Default)

    await setRolePermissions(owner, server, memberRole.id, [])

    await openChannel(member, channel)
    await expect(member.locator('#message-input')).toHaveCount(0)
    await openChannel(owner, channel)
    await expect(owner.locator('#message-input')).toBeVisible()
  })
})

// Each permission alone: the member can do its action, and only its action
test.describe('each permission alone', () => {
  test('SendMessages: can send messages', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const { server, channel } = await setupChannelWithTwoUsers(
      owner,
      member,
      secondAccount.username
    )
    await giveOnlyPermissions(owner, server, secondAccount.username, ['SendMessages'])

    await expectVisibleActions(member, server, channel, { ...NO_ACTIONS, sendMessages: true })

    await openChannel(owner, channel)
    await openChannel(member, channel)
    const text = uniqueName('custom-role')
    await sendMessage(member, text)
    await expect(owner.locator('.chat-message').filter({ hasText: text })).toBeVisible({
      timeout: ACK_TIMEOUT,
    })
  })

  test('AddMembers: can invite users and see the invitations', async ({
    page: owner,
    secondPage: member,
    secondAccount,
    createUser,
  }) => {
    const { server, channel } = await setupChannelWithTwoUsers(
      owner,
      member,
      secondAccount.username
    )
    await giveOnlyPermissions(owner, server, secondAccount.username, ['AddMembers'])
    const third = await createUser()

    await expectVisibleActions(member, server, channel, {
      ...NO_ACTIONS,
      invite: true,
      invitations: true,
    })

    await openChannel(member, channel)
    await inviteUserToServer(member, server, third.account.username)

    await gotoAndWaitForData(member, `/settings/server/${server.id}/members/invitations`)
    await expect(tableRow(member, third.account.username)).toHaveCount(1)
  })

  test('CreateChannels: can create channels, but not edit them', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const { server, channel } = await setupChannelWithTwoUsers(
      owner,
      member,
      secondAccount.username
    )
    await giveOnlyPermissions(owner, server, secondAccount.username, ['CreateChannels'])

    await expectVisibleActions(member, server, channel, { ...NO_ACTIONS, createChannel: true })

    await openChannel(member, channel)
    const created = await createChannel(member, server)
    await expect(
      member.getByRole('button', { name: `Edit channel ${created.name}`, exact: true })
    ).toHaveCount(0)

    // The owner sees the new channel
    await openChannel(owner, created)
  })

  test('UpdateChannels: can rename channels, but not delete them', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const { server, channel } = await setupChannelWithTwoUsers(
      owner,
      member,
      secondAccount.username
    )
    await giveOnlyPermissions(owner, server, secondAccount.username, ['UpdateChannels'])

    await expectVisibleActions(member, server, channel, { ...NO_ACTIONS, editChannel: true })

    await openChannel(member, channel)
    await member.getByRole('button', { name: `Edit channel ${channel.name}`, exact: true }).click()
    await expect(member.locator('.modal')).toBeVisible()
    await expect(member.getByRole('button', { name: 'Delete Channel' })).toHaveCount(0)

    const newName = uniqueName('renamed')
    const updated = member.waitForResponse(
      (res) => res.url().includes('/api/v1/chatchannels') && res.request().method() === 'PUT'
    )
    await member.getByLabel('Channel Name').fill(newName)
    await member.getByRole('button', { name: 'Update Channel', exact: true }).click()
    expect((await updated).status()).toBe(200)
    await expect(member.locator('.channel-name').filter({ hasText: newName })).toHaveCount(1)
  })

  test('DeleteChannels: can delete channels, but not rename them', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const { server, channel } = await setupChannelWithTwoUsers(
      owner,
      member,
      secondAccount.username
    )
    const other = await createChannel(owner, server)
    await giveOnlyPermissions(owner, server, secondAccount.username, ['DeleteChannels'])

    await expectVisibleActions(member, server, channel, { ...NO_ACTIONS, editChannel: true })

    await openChannel(member, channel)
    await member.getByRole('button', { name: `Edit channel ${other.name}`, exact: true }).click()
    await expect(member.locator('.modal')).toBeVisible()
    await expect(member.getByLabel('Channel Name')).toBeDisabled()
    await expect(member.getByRole('button', { name: 'Update Channel' })).toHaveCount(0)

    const deleted = member.waitForResponse(
      (res) => res.url().includes('/api/v1/chatchannels') && res.request().method() === 'DELETE'
    )
    await member.getByRole('button', { name: 'Delete Channel', exact: true }).click()
    expect((await deleted).status()).toBe(200)
    await expect(member.locator('.channel-name').filter({ hasText: other.name })).toHaveCount(0)
  })

  test('ModifyRoles: can see the roles and rename them, but not create, delete or assign them', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const { server, channel } = await setupChannelWithTwoUsers(
      owner,
      member,
      secondAccount.username
    )
    const custom = await createRole(owner, server)
    await giveOnlyPermissions(owner, server, secondAccount.username, ['ModifyRoles'])

    await expectVisibleActions(member, server, channel, { ...NO_ACTIONS, roles: true })

    await gotoAndWaitForData(member, rolesUrl(server))
    await expect(tableRow(member, custom.name)).toHaveCount(1)
    await expect(member.getByRole('button', { name: 'Create Role' })).toHaveCount(0)
    await expect(tableRow(member, custom.name).getByRole('button', { name: 'Delete' })).toHaveCount(
      0
    )

    // Rename
    await gotoAndWaitForData(member, roleUrl(server, custom.id, 'settings'))
    await expect(member.getByRole('button', { name: 'Delete Role' })).toHaveCount(0)
    const newName = uniqueName('renamed-role')
    const renamed = member.waitForResponse(
      (res) => res.url().includes(`/roles/${custom.id}`) && res.request().method() === 'PUT'
    )
    await member.locator('#update-role-name').fill(newName)
    await member.getByRole('button', { name: 'Update Role', exact: true }).click()
    expect((await renamed).status()).toBe(200)

    // Can only give the permissions they have: ModifyRoles
    await openRolePermissions(member, server, custom.id)
    for (const permission of ALL_PERMISSIONS) {
      const toggle = permissionSwitch(member, permission)
      if (permission == 'ModifyRoles') await expect(toggle).toBeEnabled()
      else await expect(toggle).toBeDisabled()
    }

    // Sees the members of the role, but cannot add or remove them
    await gotoAndWaitForData(member, roleUrl(server, custom.id, 'roleMembers'))
    await expect(member.getByRole('button', { name: 'Add Member' })).toHaveCount(0)
    await expect(member.locator('tbody').getByRole('button', { name: 'Remove' })).toHaveCount(0)
  })

  test('CreateRoles alone does not open the roles page', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const { server, channel } = await setupChannelWithTwoUsers(
      owner,
      member,
      secondAccount.username
    )
    await giveOnlyPermissions(owner, server, secondAccount.username, ['CreateRoles'])

    // Seeing the roles needs ModifyRoles
    await expectVisibleActions(member, server, channel, NO_ACTIONS)
  })

  test('CreateRoles (with ModifyRoles): can create roles', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const { server } = await setupChannelWithTwoUsers(owner, member, secondAccount.username)
    await giveOnlyPermissions(owner, server, secondAccount.username, ['ModifyRoles', 'CreateRoles'])

    const role = await createRole(member, server)

    await gotoAndWaitForData(owner, rolesUrl(server))
    await expect(tableRow(owner, role.name)).toHaveCount(1)
  })

  test('ModifyServer: can change the name and the picture of the server', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const { server, channel } = await setupChannelWithTwoUsers(
      owner,
      member,
      secondAccount.username
    )
    await giveOnlyPermissions(owner, server, secondAccount.username, ['ModifyServer'])

    await expectVisibleActions(member, server, channel, { ...NO_ACTIONS, editServerProfile: true })

    await openServerProfile(member, server)
    const newName = uniqueName('by-member')
    await profileNameInput(member).fill(newName)
    await chooseServerPicture(member)
    expect((await submitServerProfile(member, server)).status()).toBe(200)

    // The owner sees the new name and picture
    await openServerProfile(owner, server)
    await expect(profileNameInput(owner)).toHaveValue(newName)
    await expect(serverButton(owner, server)).toHaveAttribute('aria-label', newName)
    await expect(serverButton(owner, server).locator('img')).toBeVisible()
  })

  test('without ModifyServer the profile of the server is read only', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const { server } = await setupChannelWithTwoUsers(owner, member, secondAccount.username)
    // Every permission except ModifyServer
    await giveOnlyPermissions(
      owner,
      server,
      secondAccount.username,
      ALL_PERMISSIONS.filter((p) => p !== 'ModifyServer')
    )

    await openServerProfile(member, server)
    await expect(member.getByText(server.name, { exact: true }).first()).toBeVisible()
    await expect(profileForm(member)).toHaveCount(0)
    await expect(profileNameInput(member)).toHaveCount(0)
    await expect(member.locator('#server-picture-input')).toHaveCount(0)
  })

  test('ManageEmojis: sees the emojis section and can upload, rename and delete emojis', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const { server, channel } = await setupChannelWithTwoUsers(
      owner,
      member,
      secondAccount.username
    )
    await giveOnlyPermissions(owner, server, secondAccount.username, ['ManageEmojis'])

    await expectVisibleActions(member, server, channel, { ...NO_ACTIONS, emojis: true })

    await openServerEmojis(member, server)
    const emoji = await uploadEmoji(member, server)
    expect(await renameEmoji(member, emoji.name, 'member_emoji')).toBe(200)
    await expect(emojiNames(member)).toHaveText(['member_emoji'])

    // The owner sees the emoji of the member
    await openServerEmojis(owner, server)
    await expect(emojiNames(owner)).toHaveText(['member_emoji'])

    await member.getByRole('button', { name: 'Delete member_emoji', exact: true }).click()
    await expect(member.locator('#no-emojis')).toBeVisible()
  })

  test('without ManageEmojis the emojis page only shows the emojis', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const { server } = await setupChannelWithTwoUsers(owner, member, secondAccount.username)
    await openServerEmojis(owner, server)
    const emoji = await uploadEmoji(owner, server)

    // A default member (SendMessages) opens the page by its URL
    await openServerEmojis(member, server)
    await expect(emojiNames(member)).toHaveText([emoji.name])
    await expect(openUploadButton(member)).toHaveCount(0)
    await expect(member.getByRole('button', { name: `Edit ${emoji.name}` })).toHaveCount(0)
    await expect(member.getByRole('button', { name: `Delete ${emoji.name}` })).toHaveCount(0)
  })

  test('ManageStickers: sees the stickers section and can upload, rename and delete stickers', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const { server, channel } = await setupChannelWithTwoUsers(
      owner,
      member,
      secondAccount.username
    )
    await giveOnlyPermissions(owner, server, secondAccount.username, ['ManageStickers'])

    await expectVisibleActions(member, server, channel, { ...NO_ACTIONS, stickers: true })

    await openServerStickers(member, server)
    const sticker = await uploadSticker(member, server)
    expect(await renameSticker(member, sticker.name, 'Member sticker')).toBe(200)
    await expect(stickerNames(member)).toHaveText(['Member sticker'])

    // The owner sees the sticker of the member
    await openServerStickers(owner, server)
    await expect(stickerNames(owner)).toHaveText(['Member sticker'])

    await member.getByRole('button', { name: 'Delete Member sticker', exact: true }).click()
    await expect(member.locator('#no-stickers')).toBeVisible()
  })

  test('without ManageStickers the stickers page only shows the stickers', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const { server } = await setupChannelWithTwoUsers(owner, member, secondAccount.username)
    await openServerStickers(owner, server)
    const sticker = await uploadSticker(owner, server)

    // A default member (SendMessages) opens the page by its URL
    await openServerStickers(member, server)
    await expect(stickerNames(member)).toHaveText([sticker.name])
    await expect(openStickerUploadButton(member)).toHaveCount(0)
    await expect(member.getByRole('button', { name: `Edit ${sticker.name}` })).toHaveCount(0)
    await expect(member.getByRole('button', { name: `Delete ${sticker.name}` })).toHaveCount(0)
  })

  test('DeleteRoles (with ModifyRoles): can delete custom roles, not the system ones', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const { server } = await setupChannelWithTwoUsers(owner, member, secondAccount.username)
    const custom = await createRole(owner, server)
    await giveOnlyPermissions(owner, server, secondAccount.username, ['ModifyRoles', 'DeleteRoles'])

    await gotoAndWaitForData(member, rolesUrl(server))
    await expect(tableRow(member, 'Admin').getByRole('button', { name: 'Delete' })).toHaveCount(0)
    await expect(tableRow(member, 'Member').getByRole('button', { name: 'Delete' })).toHaveCount(0)

    const deleted = member.waitForResponse(
      (res) => res.url().includes(`/roles/${custom.id}`) && res.request().method() === 'DELETE'
    )
    await tableRow(member, custom.name).getByRole('button', { name: 'Delete', exact: true }).click()
    expect((await deleted).status()).toBe(200)
    await expect(tableRow(member, custom.name)).toHaveCount(0)
  })

  test('AssignRoles (with ModifyRoles): can add and remove members of a role', async ({
    page: owner,
    secondPage: member,
    secondAccount,
    createUser,
  }) => {
    const { server } = await setupChannelWithTwoUsers(owner, member, secondAccount.username)
    const third = await createUser()
    await inviteUserToServer(owner, server, third.account.username)
    await acceptInvitation(third.page, server)
    // A role without permissions: AssignRoles only lets them assign roles whose permissions they have
    const custom = await createRole(owner, server)
    await giveOnlyPermissions(owner, server, secondAccount.username, ['ModifyRoles', 'AssignRoles'])

    await addMemberToRole(member, server, custom.id, third.account.username)
    await removeMemberFromRole(member, server, custom.id, third.account.username)
  })

  test('AssignRoles cannot give the Admin role', async ({
    page: owner,
    secondPage: member,
    secondAccount,
    createUser,
  }) => {
    const { server } = await setupChannelWithTwoUsers(owner, member, secondAccount.username)
    const third = await createUser()
    await inviteUserToServer(owner, server, third.account.username)
    await acceptInvitation(third.page, server)
    const admin = await getRoleByType(owner, server, RoleType.Admin)
    await giveOnlyPermissions(owner, server, secondAccount.username, ['ModifyRoles', 'AssignRoles'])

    await gotoAndWaitForData(member, roleUrl(server, admin.id, 'roleMembers'))
    await member.getByRole('button', { name: 'Add Member', exact: true }).click()
    const added = member.waitForResponse(
      (res) => res.url().includes(`/roles/${admin.id}/members/`) && res.request().method() === 'PUT'
    )
    await member
      .locator('.modal tbody tr')
      .filter({ hasText: third.account.username })
      .getByRole('button', { name: 'Add', exact: true })
      .click()

    expect((await added).status()).toBe(403)
  })
})

test.describe('permissions are not shared between servers', () => {
  test('the owner of a server is not admin in a server of another user', async ({
    page: user1,
    secondPage: user2,
    workerAccount,
    secondAccount,
  }) => {
    // user1 owns A, user2 owns B, and each one is a member of the server of the other
    const a = await setupChannelWithTwoUsers(user1, user2, secondAccount.username)
    const b = await setupChannelWithTwoUsers(user2, user1, workerAccount.username)

    await expectVisibleActions(user1, a.server, a.channel, ALL_ACTIONS)
    await expectVisibleActions(user1, b.server, b.channel, { ...NO_ACTIONS, sendMessages: true })
    await expectVisibleActions(user2, b.server, b.channel, ALL_ACTIONS)
    await expectVisibleActions(user2, a.server, a.channel, { ...NO_ACTIONS, sendMessages: true })
  })

  test('the actions change when switching servers without reloading the page', async ({
    page: owner,
    secondPage: user2,
    secondAccount,
  }) => {
    // user2 is a member without permissions of the server of user1, and the owner of another one
    const a = await setupChannelWithTwoUsers(owner, user2, secondAccount.username)
    await giveOnlyPermissions(owner, a.server, secondAccount.username, [])
    await user2.goto('/chat')
    const own = await createTestServer(user2)
    await expect(user2.getByRole('button', { name: 'Create channel' })).toBeVisible()
    await expect(user2.locator('.inviteMemberBtn')).toBeVisible()

    // To the server of user1, from the server list (no reload)
    const permissionsOfA = user2.waitForResponse((res) =>
      res.url().includes(`/chatServers/${a.server.id}/permissions`)
    )
    await user2.locator(`a[aria-label="${a.server.name}"]`).click()
    await expect(user2).toHaveURL(new RegExp(`/chat/server/${a.server.id}$`))
    expect((await permissionsOfA).status()).toBe(200)
    await expect(user2.getByRole('button', { name: 'Create channel' })).toHaveCount(0)
    await expect(user2.locator('.inviteMemberBtn')).toHaveCount(0)
    await user2.locator('.channel-name').filter({ hasText: a.channel.name }).click()
    await expect(user2.locator('.chat-info')).toContainText(a.channel.name)
    await expect(user2.locator('#message-input')).toHaveCount(0)

    // And back to their own server
    await user2.locator(`a[aria-label="${own.name}"]`).click()
    await expect(user2).toHaveURL(new RegExp(`/chat/server/${own.id}$`))
    await expect(user2.getByRole('button', { name: 'Create channel' })).toBeVisible()
    await expect(user2.locator('.inviteMemberBtn')).toBeVisible()
  })

  test('a role of one server gives nothing in another server of the same owner', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const a = await setupChannelWithTwoUsers(owner, member, secondAccount.username)
    const b = await setupChannelWithTwoUsers(owner, member, secondAccount.username)
    await giveOnlyPermissions(owner, a.server, secondAccount.username, [
      'CreateChannels',
      'AddMembers',
      'ModifyRoles',
    ])

    await expectVisibleActions(member, a.server, a.channel, {
      ...NO_ACTIONS,
      createChannel: true,
      invite: true,
      invitations: true,
      roles: true,
    })
    // In B they are only a default member
    await expectVisibleActions(member, b.server, b.channel, { ...NO_ACTIONS, sendMessages: true })
  })

  test('the roles of another server cannot be opened through this one', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const a = await setupChannelWithTwoUsers(owner, member, secondAccount.username)
    const b = await setupChannelWithTwoUsers(owner, member, secondAccount.username)
    await giveOnlyPermissions(owner, a.server, secondAccount.username, ['ModifyRoles'])
    const adminOfB = await getRoleByType(owner, b.server, RoleType.Admin)

    // ModifyRoles in A, asking for a role of B
    const request = member.waitForResponse((res) =>
      res.url().includes(`/chatServers/${b.server.id}/roles/${adminOfB.id}`)
    )
    await member.goto(roleUrl(b.server, adminOfB.id, 'settings'))
    expect((await request).status()).toBe(403)
  })
})

test.describe('permissions that change', () => {
  test('a member loses the actions of a role when they are removed from it', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const { server, channel } = await setupChannelWithTwoUsers(
      owner,
      member,
      secondAccount.username
    )
    const role = await giveOnlyPermissions(owner, server, secondAccount.username, [
      'SendMessages',
      'CreateChannels',
    ])
    await openChannel(member, channel)
    await expect(member.getByRole('button', { name: 'Create channel' })).toBeVisible()

    await removeMemberFromRole(owner, server, role!.id, secondAccount.username)

    await expectVisibleActions(member, server, channel, NO_ACTIONS)
  })

  test('a member loses the actions of a role when the role is deleted', async ({
    page: owner,
    secondPage: member,
    secondAccount,
  }) => {
    const { server, channel } = await setupChannelWithTwoUsers(
      owner,
      member,
      secondAccount.username
    )
    const role = await giveOnlyPermissions(owner, server, secondAccount.username, ['AddMembers'])

    await gotoAndWaitForData(owner, rolesUrl(server))
    await tableRow(owner, role!.name).getByRole('button', { name: 'Delete', exact: true }).click()
    await expect(tableRow(owner, role!.name)).toHaveCount(0)

    await expectVisibleActions(member, server, channel, NO_ACTIONS)
  })

  test('the backend refuses the action when the page still shows it', async ({
    page: owner,
    secondPage: member,
    secondAccount,
    createUser,
  }) => {
    const { server, channel } = await setupChannelWithTwoUsers(
      owner,
      member,
      secondAccount.username
    )
    const role = await giveOnlyPermissions(owner, server, secondAccount.username, ['AddMembers'])
    const third = await createUser()
    await openChannel(member, channel)
    await expect(member.locator('.inviteMemberBtn')).toBeVisible()

    // The owner takes the permission while the member has the page open
    await removeMemberFromRole(owner, server, role!.id, secondAccount.username)

    const response = await submitInvitation(member, server, third.account.username)
    expect(response.status()).toBe(403)
    await expect(member.locator('#invite-member-form [role="alert"]')).toBeVisible()
  })
})

// Opening the url of a channel goes straight to its messages
test('a member without permissions can open a channel by its url', async ({
  page: owner,
  secondPage: member,
  secondAccount,
}) => {
  const { server, channel } = await setupChannelWithTwoUsers(owner, member, secondAccount.username)
  await giveOnlyPermissions(owner, server, secondAccount.username, [])

  await member.goto(channelUrl(channel))
  await expect(member.locator('.chat-info')).toContainText(channel.name)
  await expect(member.locator('#message-input')).toHaveCount(0)
})
