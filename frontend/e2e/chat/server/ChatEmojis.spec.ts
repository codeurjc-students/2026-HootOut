import { type Page } from '@playwright/test'
import { test, expect } from '../../fixtures.js'
import {
  ACK_TIMEOUT,
  channelUrl,
  conversationIdOf,
  createChannel,
  createTestServer,
  editorText,
  gotoConversation,
  setupChannelWithTwoUsers,
  type Channel,
} from './Common.js'

// One user with a new server and channel, subscribed to the channel
async function setupChannel(page: Page): Promise<Channel> {
  await page.goto('/chat')
  const server = await createTestServer(page)
  const channel = await createChannel(page, server)
  await gotoConversation(page, channelUrl(channel), conversationIdOf(channel))
  return channel
}

// Emojis in messages are images whose alt is the emoji
async function expectMessage(page: Page, text: string, emojis: string[]) {
  const message = page.locator('.chat-message .message-content').filter({ hasText: text }).first()
  await expect(message).toBeVisible({ timeout: ACK_TIMEOUT })
  await expect(message.locator('img')).toHaveCount(emojis.length)
  for (const [index, emoji] of emojis.entries()) {
    await expect(message.locator('img').nth(index)).toHaveAttribute('alt', emoji)
  }
  // The images are served: none failed and fell back to text
  await expect(message.locator('.emoji-text')).toHaveCount(0)
}

const picker = (page: Page) => page.getByRole('dialog', { name: 'Emoji picker' })
const messageInput = (page: Page) => page.locator('#message-input')

test('send an emoji picked in the emoji picker', async ({
  page: user1,
  secondPage: user2,
  secondAccount,
}) => {
  await setupChannelWithTwoUsers(user1, user2, secondAccount.username)

  await messageInput(user1).fill('hello ')
  await user1.getByRole('button', { name: 'Emojis', exact: true }).click()
  await expect(picker(user1)).toBeVisible()

  await picker(user1).getByRole('textbox', { name: 'Search emojis' }).fill('waving')
  await picker(user1).getByRole('button', { name: 'waving hand', exact: true }).click()
  await expect.poll(() => editorText(user1)).toBe('hello 👋')

  await user1.getByRole('button', { name: 'Send message', exact: true }).click()

  await expectMessage(user1, 'hello', ['👋'])
  await expectMessage(user2, 'hello', ['👋'])
})

test('the picker shows the emojis as images that load', async ({ page }) => {
  await setupChannel(page)

  await page.getByRole('button', { name: 'Emojis', exact: true }).click()
  const first = picker(page).locator('.emoji-option img').first()
  await expect(first).toHaveAttribute('alt', '😀')
  await expect(first).toHaveAttribute('src', '/emoji/1f600.png')
  // naturalWidth is 0 when the image did not load
  await expect.poll(() => first.evaluate((img: HTMLImageElement) => img.naturalWidth)).toBe(64)
})

test('the last picked emoji shows in recently used', async ({ page }) => {
  await setupChannel(page)

  await page.getByRole('button', { name: 'Emojis', exact: true }).click()
  await picker(page).getByRole('textbox', { name: 'Search emojis' }).fill('dog face')
  await picker(page).getByRole('button', { name: 'dog face', exact: true }).click()
  await page.keyboard.press('Escape')
  await expect(picker(page)).toBeHidden()

  await page.getByRole('button', { name: 'Emojis', exact: true }).click()
  await expect(picker(page).getByRole('tab', { name: 'Recently used' })).toHaveAttribute(
    'aria-selected',
    'true'
  )
  await expect(picker(page).getByRole('button', { name: 'dog face', exact: true })).toBeVisible()
})

test('write an emoji with the :shortcode autocomplete', async ({ page }) => {
  await setupChannel(page)

  await messageInput(page).pressSequentially('nice :thumbs_u')
  const suggestions = page.getByRole('listbox', { name: 'Emoji suggestions' })
  await expect(suggestions.getByRole('option').first()).toContainText(':thumbs_up:')

  // Enter picks the suggestion; it does not send the message
  await messageInput(page).press('Enter')
  await expect.poll(() => editorText(page)).toBe('nice 👍')
  await expect(page.locator('.chat-message')).toHaveCount(0)

  await messageInput(page).press('Enter')
  await expectMessage(page, 'nice', ['👍'])
})

test('a complete :shortcode: becomes its emoji', async ({ page }) => {
  await setupChannel(page)

  await messageInput(page).pressSequentially('good :dog_face:')

  await expect.poll(() => editorText(page)).toBe('good 🐶')
})

test('emojis are kept after reloading the conversation', async ({ page }) => {
  const channel = await setupChannel(page)
  // Skin tone, family (ZWJ sequence) and a flag: several code points each
  const text = 'emojis 👍🏽 👨‍👩‍👧 🇪🇸'

  await messageInput(page).fill(text)
  await page.getByRole('button', { name: 'Send message', exact: true }).click()
  await expectMessage(page, 'emojis', ['👍🏽', '👨‍👩‍👧', '🇪🇸'])
  await expect(page.locator('.pending-message')).toHaveCount(0)
  await gotoConversation(page, channelUrl(channel), conversationIdOf(channel))

  await expectMessage(page, 'emojis', ['👍🏽', '👨‍👩‍👧', '🇪🇸'])
})
