import type { CustomEmoji, EmojiItem } from '@/types'

// <:name:id>, the way a custom emoji is written in the content of a message (same as the backend)
const TOKEN_SOURCE =
  '<:([a-zA-Z0-9_]{2,32}):([0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12})>'
export const CUSTOM_EMOJI_TOKEN = new RegExp(TOKEN_SOURCE, 'g')

// :name: written by the user. Not after "<", so the name inside a token is left alone
const SHORTCODE = /(?<!<):([a-zA-Z0-9_]{2,32}):/g

export function customEmojiToken(emoji: Pick<CustomEmoji, 'id' | 'name'>): string {
  return `<:${emoji.name}:${emoji.id}>`
}

/** A custom emoji as an item of the picker and the suggestions: it writes ":name:" */
export function toEmojiItem(emoji: CustomEmoji): EmojiItem {
  return {
    emoji: `:${emoji.name}:`,
    name: emoji.name,
    shortcode: emoji.name,
    custom: { id: emoji.id, url: emoji.url },
  }
}

/** The emoji with that name, ignoring case, as names are unique in a server */
export function findCustomEmoji<T extends Pick<CustomEmoji, 'name'>>(
  emojis: T[],
  name: string
): T | undefined {
  const lower = name.toLowerCase()
  return emojis.find((x) => x.name.toLowerCase() === lower)
}

/** Searches by name ignoring case: names that start with the query go first */
export function searchCustomEmojis<T extends Pick<CustomEmoji, 'name'>>(
  emojis: T[],
  query: string,
  limit = 50
): T[] {
  const text = query.trim().toLowerCase().replace(/^:/, '').replace(/:$/, '')
  if (!text) return []
  const starts = emojis.filter((x) => x.name.toLowerCase().startsWith(text))
  const contains = emojis.filter(
    (x) => !x.name.toLowerCase().startsWith(text) && x.name.toLowerCase().includes(text)
  )
  return [...starts, ...contains].slice(0, limit)
}

/**
 * Before sending: every ":name:" of an emoji of the server becomes "<:name:id>".
 * Names that are not emojis of the server stay as they are
 */
export function toCustomEmojiTokens(
  content: string,
  emojis: Pick<CustomEmoji, 'id' | 'name'>[]
): string {
  if (emojis.length === 0 || !content.includes(':')) return content
  return content.replace(SHORTCODE, (text, name: string) => {
    const emoji = findCustomEmoji(emojis, name)
    return emoji ? customEmojiToken(emoji) : text
  })
}
