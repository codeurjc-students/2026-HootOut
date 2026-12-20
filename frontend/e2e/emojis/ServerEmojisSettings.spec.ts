import { type Page } from '@playwright/test'
import { test, expect } from '../fixtures.js'
import { createTestServer, gotoAndWaitForData, type Server } from '../chat/server/Common.js'
import {
  chooseEmojiImage,
  editModal,
  emojiNames,
  emojiRows,
  emojisUrl,
  expectEmojiImageLoaded,
  openServerEmojis,
  openUploadButton,
  renameEmoji,
  uploadEmoji,
  uploadModal,
} from './Common.js'

// Each test creates its own server, with user1 (page) as the owner

async function newServerWithEmojisPage(page: Page): Promise<Server> {
  await page.goto('/chat')
  const server = await createTestServer(page)
  await openServerEmojis(page, server)
  return server
}

test('the owner sees the Emojis section and a server starts without emojis', async ({ page }) => {
  await page.goto('/chat')
  const server = await createTestServer(page)

  await gotoAndWaitForData(page, `/settings/server/${server.id}`)
  await page.getByRole('link', { name: 'Emojis', exact: true }).click()

  await expect(page).toHaveURL(emojisUrl(server))
  await expect(page.locator('#no-emojis')).toBeVisible()
  await expect(page.locator('#emoji-count')).toHaveText('0 / 50')
})

test('upload, rename and delete an emoji', async ({ page }) => {
  const server = await newServerWithEmojisPage(page)

  // Upload: the name comes from the file
  const emoji = await uploadEmoji(page, server)
  expect(emoji.name).toBe('png_test_32x32')
  await expectEmojiImageLoaded(page, 'png_test_32x32')
  await expect(page.locator('#emoji-count')).toHaveText('1 / 50')

  // Rename from the Edit modal
  expect(await renameEmoji(page, 'png_test_32x32', 'owl')).toBe(200)
  await expect(editModal(page)).toHaveCount(0)
  await expect(emojiNames(page)).toHaveText(['owl'])
  await expectEmojiImageLoaded(page, 'owl')

  // Saved: still there after reloading
  await openServerEmojis(page, server)
  await expect(emojiNames(page)).toHaveText(['owl'])

  // Delete
  const deleted = page.waitForResponse(
    (res) => res.url().includes(`/emojis/${emoji.id}`) && res.request().method() === 'DELETE'
  )
  await page.getByRole('button', { name: 'Delete owl', exact: true }).click()
  expect((await deleted).status()).toBe(200)
  await expect(emojiRows(page)).toHaveCount(0)
  await expect(page.locator('#no-emojis')).toBeVisible()

  await openServerEmojis(page, server)
  await expect(page.locator('#no-emojis')).toBeVisible()
})

test('upload an emoji with a name of my own', async ({ page }) => {
  const server = await newServerWithEmojisPage(page)

  const emoji = await uploadEmoji(page, server, 'my_owl')

  expect(emoji.name).toBe('my_owl')
  await expect(emojiNames(page)).toHaveText(['my_owl'])
})

test('a second upload of the same file gets another name, and names cannot be repeated', async ({
  page,
}) => {
  const server = await newServerWithEmojisPage(page)
  await uploadEmoji(page, server)
  const second = await uploadEmoji(page, server)
  expect(second.name).toBe('png_test_32x32_2')
  await expect(emojiNames(page)).toHaveText(['png_test_32x32', 'png_test_32x32_2'])

  // Same name with other case: the modal stays open with the error below the name
  expect(await renameEmoji(page, 'png_test_32x32_2', 'PNG_TEST_32X32')).toBe(400)
  await expect(editModal(page).locator('[role="alert"]')).toHaveText('Please review the form.')
  await expect(editModal(page).locator('.custom-form-error:not([role="alert"])')).toHaveText(
    'There is an emoji with that name already'
  )

  // Closing the modal leaves the name as it was
  await editModal(page).getByRole('button', { name: 'close' }).click()
  await expect(emojiNames(page)).toHaveText(['png_test_32x32', 'png_test_32x32_2'])
})

test('an image that is not allowed is not uploaded', async ({ page }) => {
  await newServerWithEmojisPage(page)
  let uploads = 0
  page.on('request', (req) => {
    if (req.url().includes('/api/v1/files') && req.method() === 'POST') uploads++
  })

  await openUploadButton(page).click()
  await chooseEmojiImage(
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
    uploadModal(page).getByRole('button', { name: 'Upload Emoji', exact: true })
  ).toBeDisabled()
  expect(uploads).toBe(0)
})

test('the emojis of a server are not shown in another server', async ({ page }) => {
  const first = await newServerWithEmojisPage(page)
  await uploadEmoji(page, first)

  const second = await createTestServer(page)
  await openServerEmojis(page, second)

  await expect(page.locator('#no-emojis')).toBeVisible()
  await openServerEmojis(page, first)
  await expect(emojiNames(page)).toHaveText(['png_test_32x32'])
})
