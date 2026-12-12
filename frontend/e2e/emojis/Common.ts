import { type Page } from '@playwright/test'
import { expect } from '../fixtures.js'
import { gotoAndWaitForData, type Server } from '../chat/server/Common.js'

export const emojisUrl = (server: Server) => `/settings/server/${server.id}/emojis`

const isEmojiApi = (url: string, path: string) => url.includes(`/api/v1/serverEmoji/${path}`)

// The table of the emojis page: Emoji, Name and Actions
export const emojiRows = (page: Page) => page.locator('tbody tr')
export const emojiRow = (page: Page, name: string) =>
  emojiRows(page).filter({
    has: page.locator('td:nth-child(2)', { hasText: new RegExp(`^${name}$`) }),
  })
export const emojiNames = (page: Page) => page.locator('tbody tr td:nth-child(2)')

// "Upload Emoji: N / 50" opens the modal; the submit button of the modal is "Upload Emoji"
export const openUploadButton = (page: Page) => page.getByRole('button', { name: /^Upload Emoji:/ })
export const uploadModal = (page: Page) =>
  page.locator('.modal').filter({ has: page.locator('#create-emoji-form') })
export const editModal = (page: Page) =>
  page.locator('.modal').filter({ has: page.locator('#update-emoji-form') })

/** Opens the emojis page of the server and waits for the emojis */
export async function openServerEmojis(page: Page, server: Server): Promise<void> {
  const loaded = page.waitForResponse(
    (res) => isEmojiApi(res.url(), `${server.id}/emojis`) && res.request().method() === 'GET'
  )
  await gotoAndWaitForData(page, emojisUrl(server))
  expect((await loaded).status()).toBe(200)
}

/** Chooses the image in the upload modal (already open) and waits until it is uploaded */
export async function chooseEmojiImage(
  page: Page,
  file: string | { name: string; mimeType: string; buffer: Buffer } = 'png-test-32x32.png',
  waitForUpload = true
): Promise<void> {
  const uploaded = waitForUpload
    ? page.waitForResponse(
        (res) => res.url().includes('/api/v1/files') && res.request().method() === 'POST'
      )
    : null
  await uploadModal(page)
    .locator('#file-input')
    .setInputFiles(typeof file === 'string' ? `e2e/media/${file}` : file)
  if (uploaded) expect((await uploaded).status()).toBe(200)
}

/**
 * Uploads an emoji from the modal of the emojis page. Without a name it keeps the one that comes
 * from the file. Returns the emoji that the API created
 */
export async function uploadEmoji(
  page: Page,
  server: Server,
  name?: string,
  file = 'png-test-32x32.png'
): Promise<{ id: string; name: string }> {
  await openUploadButton(page).click()
  await chooseEmojiImage(page, file)
  if (name !== undefined) await uploadModal(page).locator('#create-emoji-name').fill(name)

  const created = page.waitForResponse(
    (res) => isEmojiApi(res.url(), `${server.id}/emoji`) && res.request().method() === 'POST'
  )
  await uploadModal(page).getByRole('button', { name: 'Upload Emoji', exact: true }).click()
  const res = await created
  expect(res.status()).toBe(200)
  const emoji = await res.json()
  await expect(uploadModal(page)).toHaveCount(0)
  await expect(emojiRow(page, emoji.name)).toHaveCount(1)
  return emoji
}

/** Renames an emoji from its Edit modal and waits for the answer of the API */
export async function renameEmoji(page: Page, from: string, to: string): Promise<number> {
  await page.getByRole('button', { name: `Edit ${from}`, exact: true }).click()
  await editModal(page).locator('#update-emoji-name').fill(to)
  const renamed = page.waitForResponse(
    (res) => res.url().includes('/api/v1/serverEmoji/') && res.request().method() === 'PUT'
  )
  await editModal(page).getByRole('button', { name: 'Update Emoji', exact: true }).click()
  return (await renamed).status()
}

/** The image of the emoji is shown: it loaded and has a size */
export async function expectEmojiImageLoaded(page: Page, name: string): Promise<void> {
  const img = emojiRow(page, name).locator('img.server-emoji-image')
  await expect(img).toHaveAttribute('alt', `:${name}:`)
  await expect
    .poll(() => img.evaluate((el: HTMLImageElement) => el.complete && el.naturalWidth > 0))
    .toBe(true)
}
