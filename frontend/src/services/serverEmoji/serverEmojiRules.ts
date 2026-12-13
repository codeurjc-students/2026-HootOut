// Same limits as the backend (ServerEmojiLimits)
export const MAX_SERVER_EMOJIS = 50
export const MAX_EMOJI_BYTES = 256 * 1024
export const MIN_EMOJI_NAME_LENGTH = 2
export const MAX_EMOJI_NAME_LENGTH = 32
export const EMOJI_NAME_PATTERN = /^[a-zA-Z0-9_]{2,32}$/
export const ALLOWED_EMOJI_TYPES = ['image/png', 'image/gif', 'image/webp', 'image/jpeg']
// For the accept attribute of the file input
export const EMOJI_FILE_ACCEPT = ALLOWED_EMOJI_TYPES.join(',')

const FALLBACK_NAME = 'emoji'

export function isValidEmojiName(name: string): boolean {
  return EMOJI_NAME_PATTERN.test(name)
}

/** The error to show for an emoji name, or undefined if it is valid */
export function emojiNameError(
  name: string,
  takenNames: Iterable<string> = []
): string | undefined {
  if (!isValidEmojiName(name)) {
    return `The name must have between ${MIN_EMOJI_NAME_LENGTH} and ${MAX_EMOJI_NAME_LENGTH} letters, numbers or underscores`
  }
  const lower = name.toLowerCase()
  for (const taken of takenNames) {
    if (taken.toLowerCase() === lower) return 'There is an emoji with that name already'
  }
  return undefined
}

/** The error to show for an image before uploading it, or undefined if it can be an emoji */
export function emojiFileError(file: Pick<File, 'type' | 'size'>): string | undefined {
  if (!ALLOWED_EMOJI_TYPES.includes(file.type)) {
    return 'The image must be a PNG, GIF, WEBP or JPEG'
  }
  if (file.size > MAX_EMOJI_BYTES) {
    return `The image cannot be larger than ${MAX_EMOJI_BYTES / 1024} KB`
  }
  return undefined
}

/**
 * A valid name for a new emoji made from the name of its file, like "party owl.png" -> "party_owl".
 * If the name is already used (ignoring case), a number is added: "party_owl_2"
 */
export function suggestEmojiName(fileName: string, takenNames: Iterable<string> = []): string {
  const withoutExtension = fileName.replace(/\.[^.]*$/, '')
  let base = withoutExtension
    .normalize('NFD')
    .replace(/[̀-ͯ]/g, '')
    .replace(/[^a-zA-Z0-9_]+/g, '_')
    .replace(/_+/g, '_')
    .replace(/^_+|_+$/g, '')
    .slice(0, MAX_EMOJI_NAME_LENGTH)
  if (base.length < MIN_EMOJI_NAME_LENGTH) base = FALLBACK_NAME

  const taken = new Set([...takenNames].map((x) => x.toLowerCase()))
  if (!taken.has(base.toLowerCase())) return base

  for (let i = 2; ; i++) {
    const suffix = `_${i}`
    const candidate = `${base.slice(0, MAX_EMOJI_NAME_LENGTH - suffix.length)}${suffix}`
    if (!taken.has(candidate.toLowerCase())) return candidate
  }
}
