const STORAGE_KEY = 'hootout.recentEmojis'
export const MAX_RECENT_EMOJIS = 24

export function getRecentEmojis(): string[] {
  try {
    const value = JSON.parse(localStorage.getItem(STORAGE_KEY) ?? '[]')
    return Array.isArray(value) ? value.filter((x) => typeof x === 'string') : []
  } catch {
    return []
  }
}

/** Puts the emoji first, without repeating it, and keeps the last MAX_RECENT_EMOJIS */
export function addRecentEmoji(emoji: string): string[] {
  const recent = [emoji, ...getRecentEmojis().filter((x) => x !== emoji)].slice(
    0,
    MAX_RECENT_EMOJIS
  )
  try {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(recent))
  } catch {
    // Storage full or blocked: recent emojis are only a convenience
  }
  return recent
}
