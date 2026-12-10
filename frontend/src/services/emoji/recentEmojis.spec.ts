import { describe, it, expect, beforeEach, vi } from 'vitest'
import { addRecentEmoji, getRecentEmojis, MAX_RECENT_EMOJIS } from '@/services/emoji/recentEmojis'

const KEY = 'hootout.recentEmojis'

describe('recentEmojis', () => {
  beforeEach(() => {
    localStorage.clear()
    vi.restoreAllMocks()
  })

  it('is empty when nothing was used', () => {
    expect(getRecentEmojis()).toEqual([])
  })

  it('puts the last used emoji first and saves it', () => {
    addRecentEmoji('😀')
    const result = addRecentEmoji('👍')

    expect(result).toEqual(['👍', '😀'])
    expect(getRecentEmojis()).toEqual(['👍', '😀'])
    expect(JSON.parse(localStorage.getItem(KEY)!)).toEqual(['👍', '😀'])
  })

  it('does not repeat an emoji used again: it moves it first', () => {
    addRecentEmoji('😀')
    addRecentEmoji('👍')

    expect(addRecentEmoji('😀')).toEqual(['😀', '👍'])
  })

  it(`keeps only the last ${MAX_RECENT_EMOJIS}`, () => {
    for (let i = 0; i < MAX_RECENT_EMOJIS + 5; i++) addRecentEmoji(`e${i}`)

    const result = getRecentEmojis()
    expect(result).toHaveLength(MAX_RECENT_EMOJIS)
    expect(result[0]).toBe(`e${MAX_RECENT_EMOJIS + 4}`)
  })

  it.each([
    ['not JSON', '{oops'],
    ['not a list', '{"a":1}'],
  ])('is empty when the saved value is %s', (_, value) => {
    localStorage.setItem(KEY, value)

    expect(getRecentEmojis()).toEqual([])
  })

  it('keeps only the texts of a saved list', () => {
    localStorage.setItem(KEY, JSON.stringify(['😀', 3, null, '👍']))

    expect(getRecentEmojis()).toEqual(['😀', '👍'])
  })

  it('still returns the list when the storage cannot save', () => {
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('QuotaExceededError')
    })

    expect(addRecentEmoji('😀')).toEqual(['😀'])
  })
})
