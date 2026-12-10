import { describe, it, expect } from 'vitest'
import { splitMessage } from '@/services/emoji/messageSegments'

describe('splitMessage', () => {
  it('returns nothing for an empty message', () => {
    expect(splitMessage('')).toEqual([])
  })

  it('keeps a message without emojis as one text', () => {
    expect(splitMessage('hello 123 #tag *bold*')).toEqual([
      { type: 'text', text: 'hello 123 #tag *bold*' },
    ])
  })

  it('splits text and emojis in order', () => {
    expect(splitMessage('hi 👋 all 😀')).toEqual([
      { type: 'text', text: 'hi ' },
      { type: 'emoji', emoji: '👋' },
      { type: 'text', text: ' all ' },
      { type: 'emoji', emoji: '😀' },
    ])
  })

  it('keeps emojis written together apart', () => {
    expect(splitMessage('😀😂')).toEqual([
      { type: 'emoji', emoji: '😀' },
      { type: 'emoji', emoji: '😂' },
    ])
  })

  it.each([
    ['skin tone', '👍🏽'],
    ['ZWJ sequence', '👨‍👩‍👧‍👦'],
    ['flag', '🇪🇸'],
    ['tag flag', '🏴󠁧󠁢󠁳󠁣󠁴󠁿'],
    ['keycap', '1️⃣'],
    ['variation selector', '❤️'],
  ])('takes a %s as one emoji', (_, emoji) => {
    expect(splitMessage(`a${emoji}b`)).toEqual([
      { type: 'text', text: 'a' },
      { type: 'emoji', emoji },
      { type: 'text', text: 'b' },
    ])
  })

  it('leaves symbols in text presentation as text', () => {
    expect(splitMessage('© 2026')).toEqual([{ type: 'text', text: '© 2026' }])
  })
})
