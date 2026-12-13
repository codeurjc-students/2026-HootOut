import { type Page } from '@playwright/test'
import { expect } from '../fixtures.js'
import { gotoAndWaitForData, type Server } from '../chat/server/Common.js'

export const stickersUrl = (server: Server) => `/settings/server/${server.id}/stickers`

const isStickerApi = (url: string, path: string) => url.includes(`/api/v1/serverSticker/${path}`)

// The table of the stickers page: Sticker, Name and Actions
export const stickerRows = (page: Page) => page.locator('tbody tr')
export const stickerRow = (page: Page, name: string) =>
  stickerRows(page).filter({
    has: page.locator('td:nth-child(2)', {
      hasText: new RegExp(`^${name.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')}$`),
    }),
  })
export const stickerNames = (page: Page) => page.locator('tbody tr td:nth-child(2)')

// "Upload Sticker: N / 20" opens the modal; the submit button of the modal is "Upload Sticker"
export const openUploadButton = (page: Page) =>
  page.getByRole('button', { name: /^Upload Sticker:/ })
export const uploadModal = (page: Page) =>
  page.locator('.modal').filter({ has: page.locator('#create-sticker-form') })
export const editModal = (page: Page) =>
  page.locator('.modal').filter({ has: page.locator('#update-sticker-form') })

/** Opens the stickers page of the server and waits for the stickers */
export async function openServerStickers(page: Page, server: Server): Promise<void> {
  const loaded = page.waitForResponse(
    (res) => isStickerApi(res.url(), `${server.id}/stickers`) && res.request().method() === 'GET'
  )
  await gotoAndWaitForData(page, stickersUrl(server))
  expect((await loaded).status()).toBe(200)
}

/** Chooses the image in the upload modal (already open) and waits until it is uploaded */
export async function chooseStickerImage(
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
 * Uploads a sticker from the modal of the stickers page. Without a name it keeps the one that comes
 * from the file. Returns the sticker that the API created
 */
export async function uploadSticker(
  page: Page,
  server: Server,
  name?: string,
  file = 'png-test-32x32.png'
): Promise<{ id: string; name: string }> {
  await openUploadButton(page).click()
  await chooseStickerImage(page, file)
  if (name !== undefined) await uploadModal(page).locator('#create-sticker-name').fill(name)

  const created = page.waitForResponse(
    (res) => isStickerApi(res.url(), `${server.id}/sticker`) && res.request().method() === 'POST'
  )
  await uploadModal(page).getByRole('button', { name: 'Upload Sticker', exact: true }).click()
  const res = await created
  expect(res.status()).toBe(200)
  const sticker = await res.json()
  await expect(uploadModal(page)).toHaveCount(0)
  await expect(stickerRow(page, sticker.name)).not.toHaveCount(0)
  return sticker
}

/** Renames a sticker from its Edit modal and waits for the answer of the API */
export async function renameSticker(page: Page, from: string, to: string): Promise<number> {
  await page.getByRole('button', { name: `Edit ${from}`, exact: true }).click()
  await editModal(page).locator('#update-sticker-name').fill(to)
  const renamed = page.waitForResponse(
    (res) => res.url().includes('/api/v1/serverSticker/') && res.request().method() === 'PUT'
  )
  await editModal(page).getByRole('button', { name: 'Update Sticker', exact: true }).click()
  return (await renamed).status()
}

/** The image of the sticker is shown: it loaded and has a size */
export async function expectStickerImageLoaded(page: Page, name: string): Promise<void> {
  const img = stickerRow(page, name).locator('img.server-sticker-image')
  await expect(img).toHaveAttribute('alt', name)
  await expect
    .poll(() => img.evaluate((el: HTMLImageElement) => el.complete && el.naturalWidth > 0))
    .toBe(true)
}
