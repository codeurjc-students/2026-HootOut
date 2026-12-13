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

type Sticker = { id: string; name: string }
type ApiSession = { api: APIRequestContext; token: string }

/**
 * API session of its own for the account, so that the stickers are created without going through
 * the settings page and without touching the refresh cookie of the pages
 */
async function apiSession(
  playwright: PlaywrightWorkerArgs['playwright'],
  account: Account,
  baseURL: string
): Promise<ApiSession> {
  const api = await playwright.request.newContext({ baseURL, ignoreHTTPSErrors: true })
  const res = await api.post('/api/v1/auth/login', {
    data: { email: account.email, password: account.password },
  })
  expect(res.ok(), `Login: ${res.status()} ${await res.text()}`).toBeTruthy()
  return { api, token: (await res.json()).accessToken }
}

async function createSticker(session: ApiSession, server: Server, name: string): Promise<Sticker> {
  const headers = { Authorization: `Bearer ${session.token}` }
  const upload = await session.api.post('/api/v1/files', {
    headers,
    multipart: {
      file: {
        name: 'sticker.png',
        mimeType: 'image/png',
        buffer: fs.readFileSync('e2e/media/png-test-32x32.png'),
      },
    },
  })
  expect(upload.ok(), `Upload: ${upload.status()} ${await upload.text()}`).toBeTruthy()

  const created = await session.api.post(`/api/v1/serverSticker/${server.id}/sticker`, {
    headers,
    data: { name, mediaFileId: (await upload.json()).id },
  })
  expect(created.ok(), `Create sticker: ${created.status()} ${await created.text()}`).toBeTruthy()
  return await created.json()
}

async function deleteSticker(session: ApiSession, server: Server, sticker: Sticker) {
  const res = await session.api.delete(`/api/v1/serverSticker/${server.id}/sticker/${sticker.id}`, {
    headers: { Authorization: `Bearer ${session.token}` },
  })
  expect(res.ok(), `Delete sticker: ${res.status()}`).toBeTruthy()
}

const messageInput = (page: Page) => page.locator('#message-input')
const stickerButton = (page: Page) => page.getByRole('button', { name: 'Stickers', exact: true })
const stickerPicker = (page: Page) => page.getByRole('dialog', { name: 'Sticker picker' })
const messages = (page: Page) => page.locator('.chat-message')

/** The last message is the sticker, as an image that loaded, and nothing is pending */
async function expectStickerMessage(page: Page, name: string) {
  await expect(page.locator('.pending-message')).toHaveCount(0, { timeout: ACK_TIMEOUT })
  const img = messages(page).first().locator('img.message-sticker')
  await expect(img).toHaveAttribute('alt', name, { timeout: ACK_TIMEOUT })
  await expect
    .poll(() => img.evaluate((el: HTMLImageElement) => el.complete && el.naturalWidth > 0))
    .toBe(true)
  await expect(messages(page).first().locator('.message-content')).toHaveCount(0)
}

/** Reloads the channel so that the page loads the stickers created through the API */
async function reopen(page: Page, channel: Channel) {
  await gotoConversation(page, channelUrl(channel), conversationIdOf(channel))
}

test('a member sends a sticker of the server and the text in the editor stays', async ({
  page: user1,
  secondPage: user2,
  secondAccount,
  workerAccount,
  playwright,
  baseURL,
}) => {
  const { server, channel } = await setupChannelWithTwoUsers(user1, user2, secondAccount.username)
  const session = await apiSession(playwright, workerAccount, baseURL!)
  await createSticker(session, server, 'Happy owl')
  await createSticker(session, server, 'Party owl')
  await reopen(user2, channel)

  // Any member can send them, not only the ones that manage stickers: the second user sends it
  await messageInput(user2).fill('not sent yet')
  await stickerButton(user2).click()
  await expect(stickerPicker(user2)).toBeVisible()
  await expect(stickerPicker(user2).locator('img')).toHaveCount(2)
  await stickerPicker(user2).getByRole('button', { name: 'Send Party owl', exact: true }).click()

  await expect(stickerPicker(user2)).toHaveCount(0)
  await expect.poll(() => editorText(user2)).toBe('not sent yet')
  await expectStickerMessage(user2, 'Party owl')
  await expectStickerMessage(user1, 'Party owl')

  // Read again from the API it is still the sticker
  await reopen(user1, channel)
  await expectStickerMessage(user1, 'Party owl')
  await session.api.dispose()
})

test('a sticker that was deleted is shown as deleted', async ({
  page: user1,
  secondPage: user2,
  secondAccount,
  workerAccount,
  playwright,
  baseURL,
}) => {
  const { server, channel } = await setupChannelWithTwoUsers(user1, user2, secondAccount.username)
  const session = await apiSession(playwright, workerAccount, baseURL!)
  const sticker = await createSticker(session, server, 'Gone owl')
  await reopen(user1, channel)

  await stickerButton(user1).click()
  await stickerPicker(user1).getByRole('button', { name: 'Send Gone owl', exact: true }).click()
  await expectStickerMessage(user2, 'Gone owl')

  await deleteSticker(session, server, sticker)
  await reopen(user2, channel)

  await expect(messages(user2).first().locator('.message-sticker-deleted')).toHaveText(
    /Deleted sticker/
  )
  await expect(messages(user2).first().locator('img')).toHaveCount(0)

  // It is no longer in the picker either
  await reopen(user1, channel)
  await stickerButton(user1).click()
  await expect(stickerPicker(user1).locator('#no-stickers-to-send')).toBeVisible()
  await session.api.dispose()
})
