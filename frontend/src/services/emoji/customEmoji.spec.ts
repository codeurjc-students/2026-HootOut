import { describe, it, expect } from 'vitest'
import {
  customEmojiToken,
  findCustomEmoji,
  searchCustomEmojis,
  toCustomEmojiTokens,
  toEmojiItem,
} from '@/services/emoji/customEmojis'

const OWL = {
  id: '0193a3c4-5b6e-7c8d-9e0f-1a2b3c4d5e6f',
  name: 'owl',
  url: 'https://media.test/owl.png',
}
const PARTY = {
  id: '0193a3c4-5b6e-7c8d-9e0f-aaaaaaaaaaaa',
  name: 'Party_Owl',
  url: 'https://media.test/party.png',
}
const EMOJIS = [OWL, PARTY]

describe('customEmojis', () => {
  it('customEmojiToken writes <:name:id>', () => {
    expect(customEmojiToken(OWL)).toBe(`<:owl:${OWL.id}>`)
  })

  it('toEmojiItem writes ":name:" and keeps the id and the URL', () => {
    expect(toEmojiItem(OWL)).toEqual({
      emoji: ':owl:',
      name: 'owl',
      shortcode: 'owl',
      custom: { id: OWL.id, url: OWL.url },
    })
  })

  it('findCustomEmoji ignores case', () => {
    expect(findCustomEmoji(EMOJIS, 'party_owl')).toBe(PARTY)
    expect(findCustomEmoji(EMOJIS, 'OWL')).toBe(OWL)
    expect(findCustomEmoji(EMOJIS, 'cat')).toBeUndefined()
  })

  describe('searchCustomEmojis', () => {
    it('puts the names that start with the query first, ignoring case', () => {
      expect(searchCustomEmojis(EMOJIS, 'ow').map((x) => x.name)).toEqual(['owl', 'Party_Owl'])
      expect(searchCustomEmojis(EMOJIS, 'PAR').map((x) => x.name)).toEqual(['Party_Owl'])
    })

    it('ignores the colons and returns nothing for an empty query', () => {
      expect(searchCustomEmojis(EMOJIS, ':owl:').map((x) => x.name)).toEqual(['owl', 'Party_Owl'])
      expect(searchCustomEmojis(EMOJIS, ' ')).toEqual([])
    })

    it('stops at the limit', () => {
      expect(searchCustomEmojis(EMOJIS, 'o', 1)).toHaveLength(1)
    })
  })

  describe('toCustomEmojiTokens', () => {
    it('turns the names of the emojis of the server into tokens', () => {
      expect(toCustomEmojiTokens('hi :owl: and :party_owl:!', EMOJIS)).toBe(
        `hi <:owl:${OWL.id}> and <:Party_Owl:${PARTY.id}>!`
      )
    })

    it('leaves the names that are not emojis of the server', () => {
      expect(toCustomEmojiTokens(':cat: :smile: 10:30:45', EMOJIS)).toBe(':cat: :smile: 10:30:45')
    })

    it('converts emojis written together', () => {
      expect(toCustomEmojiTokens(':owl::owl:', [OWL])).toBe(`<:owl:${OWL.id}><:owl:${OWL.id}>`)
    })

    it('does not touch a token that is already there', () => {
      const token = `<:owl:${OWL.id}>`
      expect(toCustomEmojiTokens(`${token} :owl:`, EMOJIS)).toBe(`${token} ${token}`)
    })

    it('without emojis (a direct conversation) the text stays the same', () => {
      expect(toCustomEmojiTokens('hi :owl:', [])).toBe('hi :owl:')
    })
  })
})
