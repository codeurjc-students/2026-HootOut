import { type Page } from '@playwright/test'
import { expect } from '../fixtures.js'
import { gotoAndWaitForData, type Server } from '../chat/server/Common.js'

export const profileUrl = (server: Server) => `/settings/server/${server.id}/profile`

export const profileForm = (page: Page) => page.locator('#server-profile-form')
export const nameInput = (page: Page) => page.locator('#server-name')
export const updateButton = (page: Page) =>
  page.getByRole('button', { name: 'Update Server', exact: true })
export const revertButton = (page: Page) =>
  page.getByRole('button', { name: 'Revert Changes', exact: true })

// The button of the server in the list of the left bar
export const serverButton = (page: Page, server: Server) =>
  page.locator(`[server-id="${server.id}"]`)

/** Opens the profile of the server and waits until the page has its data */
export async function openServerProfile(page: Page, server: Server): Promise<void> {
  await gotoAndWaitForData(page, profileUrl(server))
  await expect(page.getByText('Server Name:', { exact: true })).toBeVisible()
}

/** Chooses the picture of the server and waits until it is uploaded */
export async function chooseServerPicture(
  page: Page,
  file = 'png-test-32x32.png'
): Promise<{ id: string }> {
  const uploaded = page.waitForResponse(
    (res) => res.url().includes('/api/v1/files') && res.request().method() === 'POST'
  )
  await page.locator('#server-picture-input').setInputFiles(`e2e/media/${file}`)
  const res = await uploaded
  expect(res.status()).toBe(200)
  return await res.json()
}

/** Clicks Update Server and returns the answer of the API */
export async function submitServerProfile(page: Page, server: Server) {
  const updated = page.waitForResponse(
    (res) =>
      res.url().endsWith(`/api/v1/chatServers/${server.id}`) && res.request().method() === 'PUT'
  )
  await updateButton(page).click()
  return await updated
}

/** The image is shown: it loaded and has a size */
export async function expectImageLoaded(img: ReturnType<Page['locator']>): Promise<void> {
  await expect(img).toBeVisible()
  await expect
    .poll(() => img.evaluate((el: HTMLImageElement) => el.complete && el.naturalWidth > 0))
    .toBe(true)
}
