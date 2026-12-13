import type { CustomEmoji } from '@/types'
import { customEmojiToken } from './customEmojis'
import { emojiImageUrl } from './EmojiAssets'
import { splitMessage } from './messageSegments'

/**
 * The DOM of the message editor (a contenteditable) and the text it stands for.
 *
 * The editor only holds text nodes and emojis. Each emoji is one element that cannot be edited
 * inside: an <img> (or a <span> when the image fails) with the emoji in data-emoji, or with
 * data-custom-id and data-name for a custom emoji of the server. Its text is the emoji itself,
 * or "<:name:id>" for a custom one: the same text that is sent and that MessageContent draws.
 *
 * Offsets ("caret", "start", "end") always count characters of that text, never DOM positions.
 */

export const EDITOR_EMOJI_SIZE = 22

type EmojiElement = HTMLElement & { dataset: { emoji?: string; customId?: string; name?: string } }

function isEmojiElement(node: Node): node is EmojiElement {
  return (
    node.nodeType === Node.ELEMENT_NODE &&
    (!!(node as HTMLElement).dataset.emoji || !!(node as HTMLElement).dataset.customId)
  )
}

function emojiText(node: EmojiElement): string {
  if (node.dataset.emoji) return node.dataset.emoji
  return customEmojiToken({ id: node.dataset.customId!, name: node.dataset.name! })
}

/** Text of a node and everything inside it */
function nodeText(node: Node): string {
  if (node.nodeType === Node.TEXT_NODE) return node.textContent ?? ''
  if (isEmojiElement(node)) return emojiText(node)
  if (node.nodeType !== Node.ELEMENT_NODE && node.nodeType !== Node.DOCUMENT_FRAGMENT_NODE) {
    return ''
  }
  let text = ''
  node.childNodes.forEach((child) => (text += nodeText(child)))
  return text
}

/**
 * The text of the editor, as it is sent. Line breaks are spaces (messages have one line) and so
 * are the non-breaking spaces that some browsers write in a contenteditable
 */
export function serialize(root: Node): string {
  return nodeText(root).replace(/[\r\n\u00a0]/g, ' ')
}

/** The emoji element that contains the node, if the node is inside one (e.g. its fallback text) */
function emojiAncestor(root: Node, node: Node): EmojiElement | null {
  for (let current: Node | null = node; current && current !== root; current = current.parentNode) {
    if (isEmojiElement(current)) return current
  }
  return null
}

/** Offset in the text of a DOM position (e.g. the caret) inside the editor */
export function textOffset(root: Node, container: Node, offset: number): number {
  // A position inside an emoji counts as after it
  const emoji = emojiAncestor(root, container)
  if (emoji) {
    container = emoji.parentNode!
    offset = Array.prototype.indexOf.call(container.childNodes, emoji) + 1
  }
  const range = document.createRange()
  range.setStart(root, 0)
  range.setEnd(container, offset)
  return serialize(range.cloneContents()).length
}

/**
 * DOM position for an offset of the text. An offset in the middle of an emoji (it cannot be
 * split) goes after it
 */
export function domPosition(root: Node, offset: number): { node: Node; offset: number } {
  let left = Math.max(0, offset)

  function walk(parent: Node): { node: Node; offset: number } | null {
    const children = Array.from(parent.childNodes)
    for (let i = 0; i < children.length; i++) {
      const child = children[i]!
      if (child.nodeType === Node.TEXT_NODE) {
        const length = child.textContent?.length ?? 0
        if (left <= length) return { node: child, offset: left }
        left -= length
      } else if (isEmojiElement(child)) {
        if (left === 0) return { node: parent, offset: i }
        const length = emojiText(child).length
        if (left <= length) return { node: parent, offset: i + 1 }
        left -= length
      } else if (child.nodeType === Node.ELEMENT_NODE) {
        const found = walk(child)
        if (found) return found
      }
    }
    return null
  }

  return walk(root) ?? { node: root, offset: root.childNodes.length }
}

function setEmojiAttributes(el: HTMLElement, alt: string) {
  el.setAttribute('draggable', 'false')
  if (el instanceof HTMLImageElement) {
    el.alt = alt
    el.title = alt
    el.width = EDITOR_EMOJI_SIZE
    el.height = EDITOR_EMOJI_SIZE
  }
}

// The emoji has no image (newer than the image set, or a custom one that was deleted): its text
// is shown instead, in a span that cannot be edited, so it is still deleted as a whole
function textFallback(img: HTMLImageElement, text: string, className: string) {
  const span = document.createElement('span')
  span.className = className
  span.contentEditable = 'false'
  span.textContent = text
  Object.assign(span.dataset, img.dataset)
  img.replaceWith(span)
}

export function createUnicodeEmoji(emoji: string): HTMLElement {
  const img = document.createElement('img')
  img.className = 'emoji-image editor-emoji inline-block align-[-0.25em]'
  img.dataset.emoji = emoji
  img.src = emojiImageUrl(emoji)
  setEmojiAttributes(img, emoji)
  img.addEventListener('error', () => textFallback(img, emoji, 'emoji-text editor-emoji'), {
    once: true,
  })
  return img
}

export function createCustomEmoji(emoji: Pick<CustomEmoji, 'id' | 'name' | 'url'>): HTMLElement {
  const img = document.createElement('img')
  img.className = 'custom-emoji editor-emoji inline-block object-contain align-[-0.25em]'
  img.dataset.customId = emoji.id
  img.dataset.name = emoji.name
  setEmojiAttributes(img, `:${emoji.name}:`)
  img.addEventListener(
    'error',
    () => textFallback(img, `:${emoji.name}:`, 'emoji-text custom-emoji-text editor-emoji'),
    { once: true }
  )
  img.src = emoji.url
  return img
}

/**
 * Nodes for a text: Unicode emojis and the tokens of the custom emojis that are known become
 * emoji elements; the rest, text nodes
 */
export function buildNodes(text: string, customEmojis: CustomEmoji[]): Node[] {
  const byId = new Map(customEmojis.map((x) => [x.id.toLowerCase(), x]))
  return splitMessage(text).map((segment) => {
    if (segment.type === 'emoji') return createUnicodeEmoji(segment.emoji)
    if (segment.type === 'custom') {
      const emoji = byId.get(segment.id)
      return emoji
        ? createCustomEmoji(emoji)
        : document.createTextNode(customEmojiToken({ id: segment.id, name: segment.name }))
    }
    return document.createTextNode(segment.text)
  })
}

/** Replaces the content of the editor with the nodes of the text */
export function render(root: HTMLElement, text: string, customEmojis: CustomEmoji[]) {
  root.replaceChildren(...buildNodes(text, customEmojis))
}

/**
 * True when a text node holds something that has to be an emoji element: a Unicode emoji
 * (typed with the keyboard of the system or pasted) or the token of a known custom emoji.
 * Elements that the browser may add (<br>, <div>, <b>...) also need to go
 */
export function needsNormalize(root: HTMLElement, customEmojis: CustomEmoji[]): boolean {
  const ids = new Set(customEmojis.map((x) => x.id.toLowerCase()))
  for (const child of Array.from(root.childNodes)) {
    if (child.nodeType === Node.TEXT_NODE) {
      const segments = splitMessage(child.textContent ?? '')
      if (segments.some((s) => s.type === 'emoji' || (s.type === 'custom' && ids.has(s.id)))) {
        return true
      }
      if (/[\r\n]/.test(child.textContent ?? '')) return true
    } else if (!isEmojiElement(child)) {
      return true
    }
  }
  return false
}

/** Puts the caret (an empty selection) at an offset of the text */
export function setCaret(root: HTMLElement, offset: number) {
  const selection = document.getSelection()
  if (!selection) return
  const position = domPosition(root, offset)
  const range = document.createRange()
  range.setStart(position.node, position.offset)
  range.collapse(true)
  selection.removeAllRanges()
  selection.addRange(range)
}

/** Start and end, in the text, of the selection, if it is inside the editor */
export function getSelectionOffsets(root: HTMLElement): { start: number; end: number } | null {
  const selection = document.getSelection()
  if (!selection || selection.rangeCount === 0) return null
  const range = selection.getRangeAt(0)
  if (!root.contains(range.startContainer) || !root.contains(range.endContainer)) return null
  return {
    start: textOffset(root, range.startContainer, range.startOffset),
    end: textOffset(root, range.endContainer, range.endOffset),
  }
}
