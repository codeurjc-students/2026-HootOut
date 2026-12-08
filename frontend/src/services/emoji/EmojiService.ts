import type { EmojiGroup, EmojiItem } from '@/types'

// Newer emojis show as empty boxes on many systems, so they are left out
export const MAX_EMOJI_VERSION = 15.1

interface RawEmoji {
  emoji: string
  name: string
  slug: string
  emoji_version: string
}

interface RawGroup {
  name: string
  slug: string
  emojis: RawEmoji[]
}

let groupsPromise: Promise<EmojiGroup[]> | null = null

export function mapEmojiGroups(raw: RawGroup[], maxVersion = MAX_EMOJI_VERSION): EmojiGroup[] {
  return raw
    .map((group) => {
      const emojis: EmojiItem[] = group.emojis
        .filter((x) => Number.parseFloat(x.emoji_version) <= maxVersion)
        .map((x) => ({ emoji: x.emoji, name: x.name, shortcode: x.slug }))
      return { id: group.slug, name: group.name, icon: emojis[0]?.emoji ?? '', emojis }
    })
    .filter((group) => group.emojis.length > 0)
}

/**
 * Searches by shortcode and name, ignoring case. Shortcodes that start with the query go first,
 * then those that contain it.
 */
export function searchEmojis(groups: EmojiGroup[], query: string, limit = 50): EmojiItem[] {
  const text = query.trim().toLowerCase().replace(/^:/, '').replace(/:$/, '')
  if (!text) return []

  const starts: EmojiItem[] = []
  const contains: EmojiItem[] = []
  for (const group of groups) {
    for (const item of group.emojis) {
      if (item.shortcode.startsWith(text)) starts.push(item)
      else if (item.shortcode.includes(text) || item.name.toLowerCase().includes(text))
        contains.push(item)
    }
  }
  return [...starts, ...contains].slice(0, limit)
}

export function findByShortcode(groups: EmojiGroup[], shortcode: string): EmojiItem | undefined {
  const text = shortcode.toLowerCase()
  for (const group of groups) {
    const item = group.emojis.find((x) => x.shortcode === text)
    if (item) return item
  }
  return undefined
}

const EmojiService = {
  /** The data is about 400 KB, so it is loaded the first time it is needed and kept */
  getEmojiGroups: function (): Promise<EmojiGroup[]> {
    if (!groupsPromise) {
      groupsPromise = import('unicode-emoji-json/data-by-group.json')
        .then((module) => mapEmojiGroups(module.default as RawGroup[]))
        .catch((err) => {
          // A failed load can be retried
          groupsPromise = null
          throw err
        })
    }
    return groupsPromise
  },
}

export default EmojiService
