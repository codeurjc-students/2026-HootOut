import { describe, it, expect } from 'vitest'
import {
  getClosedShortcode,
  getShortcodeQuery,
  insertAtCaret,
  replaceRange,
} from '@/services/emoji/textInsertion'

describe('textInsertion', () => {
  describe('insertAtCaret', () => {
    it('inserts at the caret and moves the caret after the text', () => {
      expect(insertAtCaret('hello world', '😀', 5, 5)).toEqual({ value: 'hello😀 world', caret: 7 })
    })

    it('replaces the selected text', () => {
      expect(insertAtCaret('hello world', '👋', 6, 11)).toEqual({ value: 'hello 👋', caret: 8 })
    })

    it('adds at the end when there is no caret', () => {
      expect(insertAtCaret('hi', '🙂', null, null)).toEqual({ value: 'hi🙂', caret: 4 })
    })
  })

  describe('getShortcodeQuery', () => {
    it.each([
      [':sm', { query: 'sm', start: 0 }],
      ['hello :thumbs_u', { query: 'thumbs_u', start: 6 }],
      ['a\t:+1', { query: '+1', start: 2 }],
      // Right after a word or an emoji, as in "abc:smile" or "😀:dog"
      ['hello:smile', { query: 'smile', start: 5 }],
      ['😀:dog', { query: 'dog', start: 2 }],
      [`<:owl:${'0'.repeat(8)}>:dog`, { query: 'dog', start: 15 }],
    ])('finds the shortcode being written in "%s"', (value, expected) => {
      expect(getShortcodeQuery(value, value.length)).toEqual(expected)
    })

    it.each([
      ['only one character', ':s'],
      ['a time', 'at 10:30'],
      ['the name inside a custom emoji token', '<:owl'],
      ['the id inside a custom emoji token', 'hi <:owl:0193a3c4-5b6e'],
      ['a space after it', ':smile '],
      ['a closed shortcode', ':smile:'],
    ])('finds nothing with %s', (_, value) => {
      expect(getShortcodeQuery(value, value.length)).toBeNull()
    })

    it('looks only before the caret', () => {
      expect(getShortcodeQuery(':smile and more', 4)).toEqual({ query: 'smi', start: 0 })
    })
  })

  describe('getClosedShortcode', () => {
    it('finds a complete shortcode just before the caret', () => {
      expect(getClosedShortcode('hi :dog_face:', 13)).toEqual({ query: 'dog_face', start: 3 })
    })

    it('finds it after a word or an emoji too', () => {
      expect(getClosedShortcode('a:dog:', 6)).toEqual({ query: 'dog', start: 1 })
      expect(getClosedShortcode('🐱:dog:', 7)).toEqual({ query: 'dog', start: 2 })
    })

    it.each([
      ['no closing colon', ':dog_face'],
      ['a time', 'at 10:30:'],
      ['the name inside a custom emoji token', '<:owl:'],
    ])('finds nothing with %s', (_, value) => {
      expect(getClosedShortcode(value, value.length)).toBeNull()
    })
  })

  describe('replaceRange', () => {
    it('replaces the range and puts the caret after the new text', () => {
      expect(replaceRange('hi :dog_face: there', 3, 13, '🐶')).toEqual({
        value: 'hi 🐶 there',
        caret: 5,
      })
    })
  })
})
