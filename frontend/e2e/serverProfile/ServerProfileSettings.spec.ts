import { test, expect } from '../fixtures.js'
import { createTestServer, uniqueName } from '../chat/server/Common.js'
import {
  chooseServerPicture,
  expectImageLoaded,
  nameInput,
  openServerProfile,
  profileForm,
  revertButton,
  serverButton,
  submitServerProfile,
  updateButton,
} from './Common.js'

// Each test creates its own server, with user1 (page) as the owner

test('the owner changes the name and the picture, and the server list shows them', async ({
  page,
}) => {
  await page.goto('/chat')
  const server = await createTestServer(page)
  await openServerProfile(page, server)

  await expect(profileForm(page)).toBeVisible()
  await expect(nameInput(page)).toHaveValue(server.name)
  // Nothing to save yet
  await expect(updateButton(page)).toHaveCount(0)
  await expect(serverButton(page, server).locator('img')).toHaveCount(0)

  const newName = uniqueName('renamed')
  await nameInput(page).fill(newName)
  const file = await chooseServerPicture(page)
  // The preview of the picture, before saving
  await expectImageLoaded(profileForm(page).locator('img'))

  const res = await submitServerProfile(page, server)
  expect(res.status()).toBe(200)
  const body = await res.json()
  expect(body.name).toBe(newName)
  expect(body.profilePicture.mediaFileId).toBe(file.id)

  // Saved: the buttons go away and the left bar shows the new name and picture straight away
  await expect(updateButton(page)).toHaveCount(0)
  await expect(page.locator('.server-name')).toContainText(newName)
  await expect(serverButton(page, server)).toHaveAttribute('aria-label', newName)
  await expectImageLoaded(serverButton(page, server).locator('img'))

  // Still there after reloading
  await openServerProfile(page, server)
  await expect(nameInput(page)).toHaveValue(newName)
  await expectImageLoaded(profileForm(page).locator('img'))
  await expectImageLoaded(serverButton(page, server).locator('img'))
})

test('only the name can be changed, keeping the picture', async ({ page }) => {
  await page.goto('/chat')
  const server = await createTestServer(page)
  await openServerProfile(page, server)
  await chooseServerPicture(page)
  expect((await submitServerProfile(page, server)).status()).toBe(200)

  const newName = uniqueName('only-name')
  await nameInput(page).fill(newName)
  const res = await submitServerProfile(page, server)

  expect(res.status()).toBe(200)
  expect((await res.json()).profilePicture).toBeTruthy()
  await openServerProfile(page, server)
  await expect(nameInput(page)).toHaveValue(newName)
  await expectImageLoaded(profileForm(page).locator('img'))
})

test('revert changes leaves the server as it was', async ({ page }) => {
  await page.goto('/chat')
  const server = await createTestServer(page)
  await openServerProfile(page, server)

  await nameInput(page).fill('not saved name')
  await chooseServerPicture(page)
  await revertButton(page).click()

  await expect(nameInput(page)).toHaveValue(server.name)
  await expect(profileForm(page).locator('img')).toHaveCount(0)
  await expect(updateButton(page)).toHaveCount(0)

  await openServerProfile(page, server)
  await expect(nameInput(page)).toHaveValue(server.name)
})

test('a name that is too short is rejected and nothing changes', async ({ page }) => {
  await page.goto('/chat')
  const server = await createTestServer(page)
  await openServerProfile(page, server)

  await nameInput(page).fill('abcd')
  const res = await submitServerProfile(page, server)

  expect(res.status()).toBe(400)
  await expect(page.getByRole('alert')).toHaveText('Please review the form.')
  await expect(profileForm(page).locator('.custom-form-error:not([role="alert"])')).toHaveCount(1)
  await expect(serverButton(page, server)).toHaveAttribute('aria-label', server.name)

  await openServerProfile(page, server)
  await expect(nameInput(page)).toHaveValue(server.name)
})
