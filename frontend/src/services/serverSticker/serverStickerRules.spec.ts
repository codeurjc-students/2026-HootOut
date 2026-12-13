import { describe, it, expect } from 'vitest'
import {
  ALLOWED_STICKER_TYPES,
  STICKER_FILE_ACCEPT,
  MAX_STICKER_BYTES,
  stickerFileError,
  stickerNameError,
  isValidStickerName,
  suggestStickerName,
} from '@/services/serverSticker/serverStickerRules'

describe('serverStickerRules', () => {
  describe('isValidStickerName', () => {
    it.each(['ab', 'Owl_123', 'Happy owl', 'Búho feliz', 'owl-party!', 'Owl 😀', 'a'.repeat(30)])(
      'accepts %s',
      (name) => {
        expect(isValidStickerName(name)).toBe(true)
      }
    )

    it.each(['', 'a', '   ', ' a ', 'a'.repeat(31), 'line\nbreak', 'tab\there'])(
      'rejects "%s"',
      (name) => {
        expect(isValidStickerName(name)).toBe(false)
      }
    )

    it('does not count the spaces around the name', () => {
      expect(isValidStickerName(`  ${'a'.repeat(30)}  `)).toBe(true)
    })
  })

  describe('stickerNameError', () => {
    it('returns nothing for a valid name', () => {
      expect(stickerNameError(' Happy owl ')).toBeUndefined()
    })

    it('explains the length of an invalid name', () => {
      expect(stickerNameError('a')).toBe('The name must have between 2 and 30 characters')
    })
  })

  describe('stickerFileError', () => {
    it.each(ALLOWED_STICKER_TYPES)('accepts %s', (type) => {
      expect(stickerFileError({ type, size: 1000 })).toBeUndefined()
    })

    it.each(['image/svg+xml', 'image/bmp', 'text/plain', 'video/mp4', ''])(
      'rejects "%s"',
      (type) => {
        expect(stickerFileError({ type, size: 1000 })).toBe(
          'The image must be a PNG, GIF, WEBP or JPEG'
        )
      }
    )

    it('accepts an image of exactly 512 KB and rejects one byte more', () => {
      expect(stickerFileError({ type: 'image/png', size: MAX_STICKER_BYTES })).toBeUndefined()
      expect(stickerFileError({ type: 'image/png', size: MAX_STICKER_BYTES + 1 })).toBe(
        'The image cannot be larger than 512 KB'
      )
    })

    it('the file input accepts the same types', () => {
      expect(STICKER_FILE_ACCEPT.split(',')).toEqual(ALLOWED_STICKER_TYPES)
    })
  })

  describe('suggestStickerName', () => {
    it.each([
      ['owl.png', 'owl'],
      ['party_owl.gif', 'party owl'],
      ['happy   owl.webp', 'happy owl'],
      ['my-sticker (1).webp', 'my-sticker (1)'],
      ['búho.png', 'búho'],
      ['__hi__.png', 'hi'],
      ['archive.tar.gz', 'archive.tar'],
      ['NoExtension', 'NoExtension'],
    ])('%s -> %s', (fileName, expected) => {
      expect(suggestStickerName(fileName)).toBe(expected)
    })

    it.each(['a.png', '.png', '_.gif', '   .png'])(
      'uses "sticker" when %s gives a name too short',
      (f) => {
        expect(suggestStickerName(f)).toBe('sticker')
      }
    )

    it('cuts long names to 30 characters, without a space at the end', () => {
      expect(suggestStickerName(`${'a'.repeat(40)}.png`)).toBe('a'.repeat(30))
      const name = suggestStickerName(`${'a'.repeat(29)} bcd.png`)
      expect(name).toBe('a'.repeat(29))
      expect(isValidStickerName(name)).toBe(true)
    })

    it('does not add a number when another sticker has the name: names can repeat', () => {
      expect(suggestStickerName('owl.png')).toBe('owl')
    })
  })
})
