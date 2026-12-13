// Shared by the app and by vite.config.ts (which copies the images): no imports here

// Newer emojis show as empty boxes on many systems and have no image yet, so they are left out
export const MAX_EMOJI_VERSION = 15.1

/** Path where the emoji images are served */
export const EMOJI_IMAGES_PATH = '/emoji'

/**
 * Name of the image of a Unicode emoji in emoji-datasource-google: its code points in lower case
 * hexadecimal, at least 4 digits, joined by "-". "😀" is 1f600.png and "©️" is 00a9-fe0f.png
 */
export function emojiImageFile(emoji: string): string {
  return (
    Array.from(emoji)
      .map((char) => char.codePointAt(0)!.toString(16).padStart(4, '0'))
      .join('-') + '.png'
  )
}

export function emojiImageUrl(emoji: string): string {
  return `${EMOJI_IMAGES_PATH}/${emojiImageFile(emoji)}`
}
