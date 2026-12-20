import fs from 'fs'
import { type APIRequestContext, type Page, type PlaywrightWorkerArgs } from '@playwright/test'
import { test, expect, type Account } from '../../fixtures.js'
import {
  ACK_TIMEOUT,
  channelUrl,
  conversationIdOf,
  editorText,
  gotoConversation,
  setupChannelWithTwoUsers,
  type Channel,
  type Server,
} from './Common.js'

type CustomEmoji = { id: string; name: string }

/**
 * API session of its own for the account, so that the emojis are created without going through
 * the settings page and without touching the refresh cookie of the pages
 */
async function apiSession(
  playwright: PlaywrightWorkerArgs['playwright'],
  account: Account,
  baseURL: string
): Promise<{ api: APIRequestContext; token: string }> {
  const api = await playwright.request.newContext({ baseURL, ignoreHTTPSErrors: true })
  const res = await api.post('/api/v1/auth/login', {
    data: { email: account.email, password: account.password },
  })
  expect(res.ok(), `Login: ${res.status()} ${await res.text()}`).toBeTruthy()
  return { api, token: (await res.json()).accessToken }
}

async function createEmoji(
  session: { api: APIRequestContext; token: string },
  server: Server,
  name: string
): Promise<CustomEmoji> {
  const headers = { Authorization: `Bearer ${session.token}` }
  const upload = await session.api.post('/api/v1/files', {
    headers,
    multipart: {
      file: {
        name: `${name}.png`,
        mimeType: 'image/png',
        buffer: fs.readFileSync('e2e/media/png-test-32x32.png'),
      },
    },
  })
  expect(upload.ok(), `Upload: ${upload.status()} ${await upload.text()}`).toBeTruthy()

  const created = await session.api.post(`/api/v1/chatServers/${server.id}/emojis`, {
    headers,
    data: { name, mediaFileId: (await upload.json()).id },
  })
  expect(created.ok(), `Create emoji: ${created.status()} ${await created.text()}`).toBeTruthy()
  return await created.json()
}

async function deleteEmoji(
  session: { api: APIRequestContext; token: string },
  server: Server,
  emoji: CustomEmoji
): Promise<void> {
  const res = await session.api.delete(`/api/v1/chatServers/${server.id}/emojis/${emoji.id}`, {
    headers: { Authorization: `Bearer ${session.token}` },
  })
  expect(res.ok(), `Delete emoji: ${res.status()}`).toBeTruthy()
}

const messageInput = (page: Page) => page.locator('#message-input')
const picker = (page: Page) => page.getByRole('dialog', { name: 'Emoji picker' })
const sendButton = (page: Page) => page.getByRole('button', { name: 'Send message', exact: true })

const messageWith = (page: Page, text: string) =>
  page.locator('.chat-message .message-content').filter({ hasText: text }).first()

/** The message shows the custom emoji as an image that loaded */
async function expectCustomEmoji(page: Page, text: string, name: string) {
  const message = messageWith(page, text)
  await expect(message).toBeVisible({ timeout: ACK_TIMEOUT })
  await expect(page.locator('.pending-message')).toHaveCount(0, { timeout: ACK_TIMEOUT })
  const img = message.locator('img.custom-emoji')
  await expect(img).toHaveCount(1)
  await expect(img).toHaveAttribute('alt', `:${name}:`)
  await expect
    .poll(() => img.evaluate((el: HTMLImageElement) => el.complete && el.naturalWidth > 0))
    .toBe(true)
  await expect(message.locator('.custom-emoji-text')).toHaveCount(0)
}

/** Reloads the channel so that the page loads the emojis created through the API */
async function reopen(page: Page, channel: Channel) {
  // Waits for the emojis too: typing ":name:" before they arrive sends it as plain text
  const emojis = page.waitForResponse(
    (res) => new URL(res.url()).pathname.endsWith('/emojis') && res.request().method() === 'GET'
  )
  await gotoConversation(page, channelUrl(channel), conversationIdOf(channel))
  expect((await emojis).status()).toBe(200)
}

test('send a custom emoji chosen in the suggestions', async ({
  page: user1,
  secondPage: user2,
  secondAccount,
  workerAccount,
  playwright,
  baseURL,
}) => {
  const { server, channel } = await setupChannelWithTwoUsers(user1, user2, secondAccount.username)
  const session = await apiSession(playwright, workerAccount, baseURL!)
  // "owl" is also a Unicode emoji: the one of the server comes first
  const owl = await createEmoji(session, server, 'owl')
  await reopen(user1, channel)

  await messageInput(user1).fill('hoot ')
  await messageInput(user1).pressSequentially(':owl')
  const suggestions = user1.getByRole('listbox', { name: 'Emoji suggestions' })
  await expect(suggestions.locator('.custom-emoji-suggestion')).toHaveCount(1)
  await expect(suggestions.getByRole('option').first()).toHaveClass(/custom-emoji-suggestion/)
  await messageInput(user1).press('Enter')
  // In the editor it is its image, already as the token that is sent
  await expect.poll(() => editorText(user1)).toBe(`hoot <:owl:${owl.id}>`)
  await expect(messageInput(user1).locator('img.custom-emoji')).toHaveAttribute('alt', ':owl:')

  await sendButton(user1).click()

  await expectCustomEmoji(user1, 'hoot', 'owl')
  await expectCustomEmoji(user2, 'hoot', 'owl')

  // Read again from the API it is still the image
  await reopen(user2, channel)
  await expectCustomEmoji(user2, 'hoot', 'owl')
  await session.api.dispose()
})

test('send a custom emoji chosen in the server tab of the picker', async ({
  page: user1,
  secondPage: user2,
  secondAccount,
  workerAccount,
  playwright,
  baseURL,
}) => {
  const { server, channel } = await setupChannelWithTwoUsers(user1, user2, secondAccount.username)
  const session = await apiSession(playwright, workerAccount, baseURL!)
  const partyOwl = await createEmoji(session, server, 'party_owl')
  await reopen(user2, channel)

  // Any member can use them, not only the ones that manage emojis: the second user sends it
  await messageInput(user2).fill('look ')
  await user2.getByRole('button', { name: 'Emojis', exact: true }).click()
  await expect(picker(user2)).toBeVisible()
  await picker(user2).getByRole('tab', { name: server.name, exact: true }).click()
  const option = picker(user2).locator('.custom-emoji-option')
  await expect(option).toHaveCount(1)
  await option.click()
  await expect.poll(() => editorText(user2)).toBe(`look <:party_owl:${partyOwl.id}>`)

  await sendButton(user2).click()

  await expectCustomEmoji(user2, 'look', 'party_owl')
  await expectCustomEmoji(user1, 'look', 'party_owl')
  await session.api.dispose()
})

test('a custom emoji that was deleted is shown as text', async ({
  page: user1,
  secondPage: user2,
  secondAccount,
  workerAccount,
  playwright,
  baseURL,
}) => {
  const { server, channel } = await setupChannelWithTwoUsers(user1, user2, secondAccount.username)
  const session = await apiSession(playwright, workerAccount, baseURL!)
  const emoji = await createEmoji(session, server, 'gone_owl')
  await reopen(user1, channel)

  await messageInput(user1).fill('bye :gone_owl:')
  await sendButton(user1).click()
  await expectCustomEmoji(user2, 'bye', 'gone_owl')

  await deleteEmoji(session, server, emoji)
  await reopen(user2, channel)

  const message = messageWith(user2, 'bye')
  await expect(message.locator('.custom-emoji-text')).toHaveText(':gone_owl:')
  await expect(message.locator('img.custom-emoji')).toHaveCount(0)
  await session.api.dispose()
})
