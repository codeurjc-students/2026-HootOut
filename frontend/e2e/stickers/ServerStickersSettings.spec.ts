import { type Page } from '@playwright/test'
import { test, expect } from '../fixtures.js'
import { createTestServer, gotoAndWaitForData, type Server } from '../chat/server/Common.js'
import {
  chooseStickerImage,
  editModal,
  stickerNames,
  stickerRows,
  stickersUrl,
  expectStickerImageLoaded,
  openServerStickers,
  openUploadButton,
  renameSticker,
  uploadSticker,
  uploadModal,
} from './Common.js'

// Each test creates its own server, with user1 (page) as the owner

async function newServerWithStickersPage(page: Page): Promise<Server> {
  await page.goto('/chat')
  const server = await createTestServer(page)
  await openServerStickers(page, server)
  return server
}

test('the owner sees the Stickers section and a server starts without stickers', async ({
  page,
}) => {
  await page.goto('/chat')
  const server = await createTestServer(page)

  await gotoAndWaitForData(page, `/settings/server/${server.id}`)
  await page.getByRole('link', { name: 'Stickers', exact: true }).click()

  await expect(page).toHaveURL(stickersUrl(server))
  await expect(page.locator('#no-stickers')).toBeVisible()
  await expect(page.locator('#sticker-count')).toHaveText('0 / 20')
})

test('upload, rename and delete a sticker', async ({ page }) => {
  const server = await newServerWithStickersPage(page)

  // Upload: the name comes from the file
  const sticker = await uploadSticker(page, server)
  expect(sticker.name).toBe('png-test-32x32')
  await expectStickerImageLoaded(page, 'png-test-32x32')
  await expect(page.locator('#sticker-count')).toHaveText('1 / 20')

  // Rename from the Edit modal: the spaces around the name are not saved
  expect(await renameSticker(page, 'png-test-32x32', '  Happy owl  ')).toBe(200)
  await expect(editModal(page)).toHaveCount(0)
  await expect(stickerNames(page)).toHaveText(['Happy owl'])
  await expectStickerImageLoaded(page, 'Happy owl')

  // Saved: still there after reloading
  await openServerStickers(page, server)
  await expect(stickerNames(page)).toHaveText(['Happy owl'])

  // Delete
  const deleted = page.waitForResponse(
    (res) => res.url().includes(`/sticker/${sticker.id}`) && res.request().method() === 'DELETE'
  )
  await page.getByRole('button', { name: 'Delete Happy owl', exact: true }).click()
  expect((await deleted).status()).toBe(200)
  await expect(stickerRows(page)).toHaveCount(0)
  await expect(page.locator('#no-stickers')).toBeVisible()

  await openServerStickers(page, server)
  await expect(page.locator('#no-stickers')).toBeVisible()
})

test('upload a sticker with a name of my own', async ({ page }) => {
  const server = await newServerWithStickersPage(page)

  const sticker = await uploadSticker(page, server, 'My owl!')

  expect(sticker.name).toBe('My owl!')
  await expect(stickerNames(page)).toHaveText(['My owl!'])
})

test('several stickers can have the same name', async ({ page }) => {
  const server = await newServerWithStickersPage(page)
  await uploadSticker(page, server)
  const second = await uploadSticker(page, server)
  expect(second.name).toBe('png-test-32x32')
  await expect(stickerNames(page)).toHaveText(['png-test-32x32', 'png-test-32x32'])

  // A name too short: the modal stays open with the error below the name
  await stickerRows(page)
    .nth(1)
    .getByRole('button', { name: 'Edit png-test-32x32', exact: true })
    .click()
  await editModal(page).locator('#update-sticker-name').fill('a')
  const renamed = page.waitForResponse(
    (res) => res.url().includes('/api/v1/serverSticker/') && res.request().method() === 'PUT'
  )
  await editModal(page).getByRole('button', { name: 'Update Sticker', exact: true }).click()
  expect((await renamed).status()).toBe(400)
  await expect(editModal(page).locator('[role="alert"]')).toHaveText('Please review the form.')
  await expect(editModal(page).locator('.custom-form-error:not([role="alert"])')).toHaveText(
    'The name must have between 2 and 30 characters'
  )

  // Closing the modal leaves the name as it was
  await editModal(page).getByRole('button', { name: 'close' }).click()
  await expect(stickerNames(page)).toHaveText(['png-test-32x32', 'png-test-32x32'])
})

test('an image that is not allowed is not uploaded', async ({ page }) => {
  await newServerWithStickersPage(page)
  let uploads = 0
  page.on('request', (req) => {
    if (req.url().includes('/api/v1/files') && req.method() === 'POST') uploads++
  })

  await openUploadButton(page).click()
  await chooseStickerImage(
    page,
    {
      name: 'icon.svg',
      mimeType: 'image/svg+xml',
      buffer: Buffer.from('<svg xmlns="http://www.w3.org/2000/svg"></svg>'),
    },
    false
  )

  await expect(uploadModal(page).locator('.custom-form-error')).toHaveText(
    'The image must be a PNG, GIF, WEBP or JPEG'
  )
  await expect(
    uploadModal(page).getByRole('button', { name: 'Upload Sticker', exact: true })
  ).toBeDisabled()
  expect(uploads).toBe(0)
})

test('the stickers of a server are not shown in another server', async ({ page }) => {
  const first = await newServerWithStickersPage(page)
  await uploadSticker(page, first)

  const second = await createTestServer(page)
  await openServerStickers(page, second)

  await expect(page.locator('#no-stickers')).toBeVisible()
  await openServerStickers(page, first)
  await expect(stickerNames(page)).toHaveText(['png-test-32x32'])
})
