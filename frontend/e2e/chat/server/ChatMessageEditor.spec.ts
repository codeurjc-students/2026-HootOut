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
  type Channel,
} from './Common.js'

// The message editor: one line of text where the emojis are images

async function setupChannel(page: Page): Promise<Channel> {
  await page.goto('/chat')
  const server = await createTestServer(page)
  const channel = await createChannel(page, server)
  await gotoConversation(page, channelUrl(channel), conversationIdOf(channel))
  return channel
}

const editor = (page: Page) => page.locator('#message-input')
const editorEmojis = (page: Page) => editor(page).locator('img.editor-emoji')
const picker = (page: Page) => page.getByRole('dialog', { name: 'Emoji picker' })
const sendButton = (page: Page) => page.getByRole('button', { name: 'Send message', exact: true })

/** The message that was sent has this content: its text and the alt of its emoji images */
async function expectSent(page: Page, text: string, emojis: string[]) {
  const message = page.locator('.chat-message .message-content').filter({ hasText: text }).first()
  await expect(message).toBeVisible({ timeout: ACK_TIMEOUT })
  await expect(message.locator('img')).toHaveCount(emojis.length)
  for (const [index, emoji] of emojis.entries()) {
    await expect(message.locator('img').nth(index)).toHaveAttribute('alt', emoji)
  }
}

/** Pastes with a clipboard that has text and HTML, as a copy from another page */
async function paste(page: Page, text: string, html: string) {
  await editor(page).evaluate(
    (el, { text, html }) => {
      const data = new DataTransfer()
      data.setData('text/plain', text)
      data.setData('text/html', html)
      el.dispatchEvent(
        new ClipboardEvent('paste', { clipboardData: data, bubbles: true, cancelable: true })
      )
    },
    { text, html }
  )
}

test('an emoji typed with the keyboard of the system is an image, deleted with one Backspace', async ({
  page,
}) => {
  await setupChannel(page)
  await editor(page).click()

  // What the emoji keyboard of the system writes: the emoji as text
  await page.keyboard.type('hi ')
  await page.keyboard.insertText('👨‍👩‍👧')
  await page.keyboard.type(' ok')
  await expect(editorEmojis(page)).toHaveCount(1)
  await expect(editorEmojis(page)).toHaveAttribute('alt', '👨‍👩‍👧')
  await expect.poll(() => editorText(page)).toBe('hi 👨‍👩‍👧 ok')

  // The caret moves over the emoji in one step: 4 times left is before it
  for (let i = 0; i < 4; i++) await page.keyboard.press('ArrowLeft')
  await page.keyboard.type('X')
  await expect.poll(() => editorText(page)).toBe('hi X👨‍👩‍👧 ok')

  // Backspace after the emoji deletes all of it, not one of its code points
  await page.keyboard.press('ArrowRight')
  await page.keyboard.press('Backspace')
  await expect(editorEmojis(page)).toHaveCount(0)
  await expect.poll(() => editorText(page)).toBe('hi X ok')

  await page.keyboard.insertText('🎉')
  await page.keyboard.press('Enter')
  await expectSent(page, 'hi', ['🎉'])
  await expect.poll(() => editorText(page)).toBe('')
})

test('the emoji of the picker goes where the caret was, and the caret stays after it', async ({
  page,
}) => {
  await setupChannel(page)
  await editor(page).click()
  await page.keyboard.type('hello world')
  for (let i = 0; i < 6; i++) await page.keyboard.press('ArrowLeft')

  await page.getByRole('button', { name: 'Emojis', exact: true }).click()
  await picker(page).getByRole('textbox', { name: 'Search emojis' }).fill('waving')
  await picker(page).getByRole('button', { name: 'waving hand', exact: true }).click()
  await page.keyboard.press('Escape')
  await expect(picker(page)).toBeHidden()

  await page.keyboard.type('!')
  await expect.poll(() => editorText(page)).toBe('hello👋! world')
})

test('only plain text is pasted, in one line', async ({ page }) => {
  await setupChannel(page)
  await editor(page).click()
  await page.keyboard.type('a ')

  await paste(
    page,
    'bold\nnext line 😀',
    '<b>bold</b><br>next line <img src="https://example.com/x.png">'
  )

  await expect(editor(page).locator('b, br')).toHaveCount(0)
  await expect(editorEmojis(page)).toHaveCount(1)
  await expect.poll(() => editorText(page)).toBe('a bold next line 😀')

  // The caret is after what was pasted
  await page.keyboard.type('!')
  await expect.poll(() => editorText(page)).toBe('a bold next line 😀!')
})

test('Shift+Enter does not add a line and bold does not apply', async ({ page }) => {
  await setupChannel(page)
  await editor(page).click()
  await page.keyboard.type('one')

  await page.keyboard.press('Shift+Enter')
  await page.keyboard.press('ControlOrMeta+b')
  await page.keyboard.type(' two')

  await expect(editor(page).locator('br, div, b, strong')).toHaveCount(0)
  await expect.poll(() => editorText(page)).toBe('one two')
  await expect(page.locator('.chat-message')).toHaveCount(0)
})

test('a character composed with an IME is written once it is confirmed, and Enter then sends', async ({
  page,
  browserName,
}) => {
  test.skip(browserName !== 'chromium', 'The composition is driven through the Chrome protocol')
  await setupChannel(page)
  await editor(page).click()
  const cdp = await page.context().newCDPSession(page)

  await cdp.send('Input.imeSetComposition', { text: 'にほ', selectionStart: 2, selectionEnd: 2 })
  // Enter while composing only confirms the character: nothing is sent
  await cdp.send('Input.insertText', { text: '日本' })
  await expect.poll(() => editorText(page)).toBe('日本')
  await expect(page.locator('.chat-message')).toHaveCount(0)

  await page.keyboard.press('Enter')
  await expectSent(page, '日本', [])
})

test(`a message longer than 6000 characters cannot be sent`, async ({ page }) => {
  await setupChannel(page)
  await editor(page).click()

  await page.keyboard.insertText('a'.repeat(5999))
  await expect(page.locator('#message-length')).toHaveText('5999 / 6000')
  await expect(sendButton(page)).toBeEnabled()

  // An emoji counts 2
  await page.keyboard.insertText('😀')
  await expect(page.locator('#message-length')).toHaveText('6001 / 6000')
  await expect(sendButton(page)).toBeDisabled()
  await page.keyboard.press('Enter')
  await expect(page.locator('.pending-message')).toHaveCount(0)

  await page.keyboard.press('Backspace')
  await expect(sendButton(page)).toBeEnabled()
})

test('several emojis of the picker in the middle of the text go one after the other', async ({
  page,
}) => {
  await setupChannel(page)
  await editor(page).click()
  await page.keyboard.type('hello world')
  for (let i = 0; i < 6; i++) await page.keyboard.press('ArrowLeft')

  await page.getByRole('button', { name: 'Emojis', exact: true }).click()
  await picker(page).getByRole('textbox', { name: 'Search emojis' }).fill('waving')
  await picker(page).getByRole('button', { name: 'waving hand', exact: true }).click()
  await picker(page).getByRole('textbox', { name: 'Search emojis' }).fill('party popper')
  await picker(page).getByRole('button', { name: 'party popper', exact: true }).click()
  await expect.poll(() => editorText(page)).toBe('hello👋🎉 world')

  // The caret is in the editor, after the last emoji: writing goes there
  await expect(editor(page)).toBeFocused()
  await page.keyboard.type('!')
  await expect.poll(() => editorText(page)).toBe('hello👋🎉! world')
})

test('a click between two emojis puts the caret there', async ({ page }) => {
  await setupChannel(page)
  await editor(page).click()
  await page.keyboard.type('a')
  await page.keyboard.insertText('😀🎉🐶')
  await page.keyboard.type('b')
  const [first, second] = await editorEmojis(page).all()

  // On the right half of the first emoji: after it
  const box = (await first!.boundingBox())!
  await page.mouse.click(box.x + box.width * 0.75, box.y + box.height / 2)
  await page.keyboard.type('X')
  await expect.poll(() => editorText(page)).toBe('a😀X🎉🐶b')

  // On the left half of the second one: before it
  const box2 = (await second!.boundingBox())!
  await page.mouse.click(box2.x + box2.width * 0.25, box2.y + box2.height / 2)
  await page.keyboard.type('Y')
  await expect.poll(() => editorText(page)).toBe('a😀XY🎉🐶b')
})

test('the autocomplete works after text and after another emoji', async ({ page }) => {
  await setupChannel(page)
  await editor(page).click()
  const suggestions = page.getByRole('listbox', { name: 'Emoji suggestions' })

  await page.keyboard.type('abc:thumbs_u')
  await expect(suggestions.getByRole('option').first()).toContainText(':thumbs_up:')
  await page.keyboard.press('Enter')
  await expect.poll(() => editorText(page)).toBe('abc👍')

  // Right after the emoji, with and without the closing colon
  await page.keyboard.type(':dog_face:')
  await expect.poll(() => editorText(page)).toBe('abc👍🐶')
  await page.keyboard.type(':cat_fa')
  await expect(suggestions.getByRole('option').first()).toContainText(':cat_face:')
  await page.keyboard.press('Tab')
  await expect.poll(() => editorText(page)).toBe('abc👍🐶🐱')

  // A time is not a shortcode
  await page.keyboard.type(' at 10:30')
  await expect(suggestions).toHaveCount(0)
})

test('copy and paste in the editor keeps the emojis as images', async ({ page, context }) => {
  await context.grantPermissions(['clipboard-read', 'clipboard-write'])
  await setupChannel(page)
  await editor(page).click()
  await page.keyboard.type('hi ')
  await page.keyboard.insertText('😀🎉')
  await page.keyboard.type(' bye')

  await page.keyboard.press('ControlOrMeta+a')
  await page.keyboard.press('ControlOrMeta+c')
  await page.keyboard.press('End')
  await page.keyboard.press('ControlOrMeta+v')

  await expect.poll(() => editorText(page)).toBe('hi 😀🎉 byehi 😀🎉 bye')
  await expect(editorEmojis(page)).toHaveCount(4)
})
