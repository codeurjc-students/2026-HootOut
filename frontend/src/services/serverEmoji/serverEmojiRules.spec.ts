import { describe, it, expect } from 'vitest'
import {
  ALLOWED_EMOJI_TYPES,
  EMOJI_FILE_ACCEPT,
  MAX_EMOJI_BYTES,
  emojiFileError,
  emojiNameError,
  isValidEmojiName,
  suggestEmojiName,
} from '@/services/serverEmoji/serverEmojiRules'

describe('serverEmojiRules', () => {
  describe('isValidEmojiName', () => {
    it.each(['ab', 'Owl_123', '__', 'a'.repeat(32)])('accepts %s', (name) => {
      expect(isValidEmojiName(name)).toBe(true)
    })

    it.each(['', 'a', 'a'.repeat(33), 'with space', 'with-dash', 'ñandu', 'owl😀', ':owl:'])(
      'rejects "%s"',
      (name) => {
        expect(isValidEmojiName(name)).toBe(false)
      }
    )
  })

  describe('emojiNameError', () => {
    it('returns nothing for a valid and free name', () => {
      expect(emojiNameError('hoot', ['other'])).toBeUndefined()
    })

    it('explains the format of an invalid name', () => {
      expect(emojiNameError('a b')).toContain('letters, numbers or underscores')
    })

    it('rejects a name already used, ignoring case', () => {
      expect(emojiNameError('HOOT', ['hoot'])).toBe('There is an emoji with that name already')
    })
  })

  describe('emojiFileError', () => {
    it.each(ALLOWED_EMOJI_TYPES)('accepts %s', (type) => {
      expect(emojiFileError({ type, size: 1000 })).toBeUndefined()
    })

    it.each(['image/svg+xml', 'image/bmp', 'text/plain', 'video/mp4', ''])(
      'rejects "%s"',
      (type) => {
        expect(emojiFileError({ type, size: 1000 })).toBe(
          'The image must be a PNG, GIF, WEBP or JPEG'
        )
      }
    )

    it('accepts an image of exactly 256 KB and rejects one byte more', () => {
      expect(emojiFileError({ type: 'image/png', size: MAX_EMOJI_BYTES })).toBeUndefined()
      expect(emojiFileError({ type: 'image/png', size: MAX_EMOJI_BYTES + 1 })).toBe(
        'The image cannot be larger than 256 KB'
      )
    })

    it('the file input accepts the same types', () => {
      expect(EMOJI_FILE_ACCEPT.split(',')).toEqual(ALLOWED_EMOJI_TYPES)
    })
  })

  describe('suggestEmojiName', () => {
    it.each([
      ['owl.png', 'owl'],
      ['party owl.gif', 'party_owl'],
      ['my-emoji (1).webp', 'my_emoji_1'],
      ['búho.png', 'buho'],
      ['__hi__.png', 'hi'],
      ['archive.tar.gz', 'archive_tar'],
      ['NoExtension', 'NoExtension'],
    ])('%s -> %s', (fileName, expected) => {
      expect(suggestEmojiName(fileName)).toBe(expected)
    })

    it.each(['a.png', '😀.png', '.png', '-.gif'])(
      'uses "emoji" when %s gives a name too short',
      (f) => {
        expect(suggestEmojiName(f)).toBe('emoji')
      }
    )

    it('cuts long names to 32 characters', () => {
      const name = suggestEmojiName(`${'a'.repeat(40)}.png`)
      expect(name).toBe('a'.repeat(32))
      expect(isValidEmojiName(name)).toBe(true)
    })

    it('adds a number when the name is taken, ignoring case', () => {
      expect(suggestEmojiName('owl.png', ['OWL'])).toBe('owl_2')
      expect(suggestEmojiName('owl.png', ['owl', 'owl_2', 'Owl_3'])).toBe('owl_4')
    })

    it('keeps 32 characters at most when adding the number', () => {
      const long = 'a'.repeat(32)
      const name = suggestEmojiName(`${long}.png`, [long])
      expect(name).toBe(`${'a'.repeat(30)}_2`)
      expect(isValidEmojiName(name)).toBe(true)
    })
  })
})
