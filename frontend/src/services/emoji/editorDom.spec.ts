import { describe, it, expect, beforeEach } from 'vitest'
import {
  buildNodes,
  domPosition,
  getSelectionOffsets,
  needsNormalize,
  render,
  serialize,
  setCaret,
  textOffset,
} from './editorDom'
import type { CustomEmoji } from '@/types'

const OWL: CustomEmoji = {
  id: '0193a3c4-5b6e-7c8d-9e0f-1a2b3c4d5e6f',
  name: 'owl',
  url: 'https://media.test/owl.png',
}
const OWL_TOKEN = `<:owl:${OWL.id}>`

let root: HTMLDivElement

function editor(text: string, customEmojis: CustomEmoji[] = [OWL]) {
  render(root, text, customEmojis)
  return root
}

describe('editorDom', () => {
  beforeEach(() => {
    document.body.replaceChildren()
    root = document.createElement('div')
    root.contentEditable = 'true'
    document.body.appendChild(root)
  })

  describe('render and serialize', () => {
    it('draws Unicode emojis and known custom emojis as images, the rest as text', () => {
      editor(`hi 👋🏽 ${OWL_TOKEN}!`)

      const nodes = Array.from(root.childNodes)
      expect(nodes.map((x) => x.nodeName)).toEqual(['#text', 'IMG', '#text', 'IMG', '#text'])
      const [, wave, , owl] = nodes as HTMLImageElement[]
      expect(wave!.dataset.emoji).toBe('👋🏽')
      expect(wave!.alt).toBe('👋🏽')
      expect(wave!.getAttribute('src')).toBe('/emoji/1f44b-1f3fd.png')
      expect(owl!.dataset.customId).toBe(OWL.id)
      expect(owl!.alt).toBe(':owl:')
      expect(owl!.getAttribute('src')).toBe(OWL.url)
      expect(owl!.getAttribute('draggable')).toBe('false')
    })

    it('gives back the same text it drew', () => {
      const text = `a 👨‍👩‍👧 b ${OWL_TOKEN} 🇪🇸 1️⃣ c`
      expect(serialize(editor(text))).toBe(text)
    })

    it('leaves the token of an emoji it does not know as text', () => {
      const unknown = '<:ghost:0193a3c4-5b6e-7c8d-9e0f-000000000000>'
      editor(`boo ${unknown}`)

      expect(root.querySelectorAll('img')).toHaveLength(0)
      expect(serialize(root)).toBe(`boo ${unknown}`)
    })

    it('uses the current name of the emoji in the text', () => {
      editor(`<:old_name:${OWL.id}>`)

      expect(serialize(root)).toBe(OWL_TOKEN)
    })

    it('turns line breaks and non-breaking spaces into spaces', () => {
      root.replaceChildren(document.createTextNode('a\nb c'))

      expect(serialize(root)).toBe('a b c')
    })

    it('reads the text of elements the browser may add', () => {
      const span = document.createElement('span')
      span.append('in ', ...buildNodes('😀', []))
      root.replaceChildren(document.createTextNode('out '), span)

      expect(serialize(root)).toBe('out in 😀')
    })

    it('an image that fails becomes its text, still as one emoji', () => {
      editor(`x ${OWL_TOKEN} 🫨`)
      const [owl, shaking] = Array.from(root.querySelectorAll('img'))

      owl!.dispatchEvent(new Event('error'))
      shaking!.dispatchEvent(new Event('error'))

      const fallbacks = Array.from(root.querySelectorAll('span'))
      expect(fallbacks.map((x) => x.textContent)).toEqual([':owl:', '🫨'])
      expect(fallbacks.every((x) => x.contentEditable === 'false')).toBe(true)
      expect(serialize(root)).toBe(`x ${OWL_TOKEN} 🫨`)
    })
  })

  describe('offsets', () => {
    it('counts the emojis by the length of their text', () => {
      editor(`ab😀${OWL_TOKEN}c`)
      const [ab, smile, owl, c] = Array.from(root.childNodes)

      expect(textOffset(root, ab!, 1)).toBe(1)
      expect(textOffset(root, root, 1)).toBe(2) // before 😀
      expect(textOffset(root, root, 2)).toBe(4) // after 😀 (2 UTF-16 units)
      expect(textOffset(root, c!, 1)).toBe(4 + OWL_TOKEN.length + 1)
      expect(smile).toBeInstanceOf(HTMLImageElement)
      expect(owl).toBeInstanceOf(HTMLImageElement)
    })

    it('a position inside an emoji counts as after it', () => {
      editor(`a ${OWL_TOKEN}`)
      root.querySelector('img')!.dispatchEvent(new Event('error'))
      const fallbackText = root.querySelector('span')!.firstChild!

      expect(textOffset(root, fallbackText, 1)).toBe(2 + OWL_TOKEN.length)
    })

    it('finds the DOM position of an offset, never inside an emoji', () => {
      editor('ab😀cd')
      const [ab, , cd] = Array.from(root.childNodes)

      expect(domPosition(root, 1)).toEqual({ node: ab, offset: 1 })
      expect(domPosition(root, 2)).toEqual({ node: ab, offset: 2 })
      // In the middle of the emoji (its 2 units): after it
      expect(domPosition(root, 3)).toEqual({ node: root, offset: 2 })
      expect(domPosition(root, 5)).toEqual({ node: cd, offset: 1 })
      expect(domPosition(root, 99)).toEqual({ node: root, offset: 3 })
    })

    it('puts the caret at an offset and reads the selection back', () => {
      editor(`hi ${OWL_TOKEN} there`)

      setCaret(root, 3 + OWL_TOKEN.length + 1)

      const offsets = 3 + OWL_TOKEN.length + 1
      expect(getSelectionOffsets(root)).toEqual({ start: offsets, end: offsets })
    })

    it('has no selection when it is outside the editor', () => {
      const other = document.createElement('p')
      other.textContent = 'outside'
      document.body.appendChild(other)
      document.getSelection()!.selectAllChildren(other)

      expect(getSelectionOffsets(root)).toBeNull()
    })
  })

  describe('needsNormalize', () => {
    it('is false for text and emoji elements only', () => {
      editor(`plain 😀 ${OWL_TOKEN}`)

      expect(needsNormalize(root, [OWL])).toBe(false)
    })

    it('is true for an emoji or a known token written as text', () => {
      root.replaceChildren(document.createTextNode('typed 😀'))
      expect(needsNormalize(root, [])).toBe(true)

      root.replaceChildren(document.createTextNode(`pasted ${OWL_TOKEN}`))
      expect(needsNormalize(root, [OWL])).toBe(true)
      expect(needsNormalize(root, [])).toBe(false)
    })

    it('is true for elements the browser added', () => {
      root.replaceChildren(document.createTextNode('a'), document.createElement('br'))

      expect(needsNormalize(root, [])).toBe(true)
    })
  })
})
