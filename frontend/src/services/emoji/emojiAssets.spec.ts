import { describe, it, expect } from 'vitest'
import { emojiImageFile, emojiImageUrl } from '@/services/emoji/emojiAssets'

describe('emojiAssets', () => {
  it.each([
    ['one code point', '😀', '1f600.png'],
    ['skin tone', '👍🏽', '1f44d-1f3fd.png'],
    ['ZWJ sequence', '👨‍👩‍👧', '1f468-200d-1f469-200d-1f467.png'],
    ['flag', '🇪🇸', '1f1ea-1f1f8.png'],
    ['short code point, padded to 4 digits', '©️', '00a9-fe0f.png'],
    ['keycap', '1️⃣', '0031-fe0f-20e3.png'],
  ])('names the image of an emoji with %s', (_, emoji, file) => {
    expect(emojiImageFile(emoji)).toBe(file)
  })

  it('serves the images from /emoji', () => {
    expect(emojiImageUrl('😀')).toBe('/emoji/1f600.png')
  })
})
