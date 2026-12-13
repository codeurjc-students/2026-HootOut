// Same limits as the backend (ServerStickerLimits)
export const MAX_SERVER_STICKERS = 20
export const MAX_STICKER_BYTES = 512 * 1024
export const MIN_STICKER_NAME_LENGTH = 2
export const MAX_STICKER_NAME_LENGTH = 30
export const ALLOWED_STICKER_TYPES = ['image/png', 'image/gif', 'image/webp', 'image/jpeg']
// For the accept attribute of the file input
export const STICKER_FILE_ACCEPT = ALLOWED_STICKER_TYPES.join(',')

const FALLBACK_NAME = 'sticker'
const CONTROL_CHARACTERS = /[\u0000-\u001f\u007f-\u009f]/

/**
 * A sticker is not written in the text, so its name can have spaces and any character but control
 * ones. It counts without the spaces around it, which are not saved
 */
export function isValidStickerName(name: string): boolean {
  const trimmed = name.trim()
  return (
    trimmed.length >= MIN_STICKER_NAME_LENGTH &&
    trimmed.length <= MAX_STICKER_NAME_LENGTH &&
    !CONTROL_CHARACTERS.test(trimmed)
  )
}

/**
 * The error to show for a sticker name, or undefined if it is valid. Several stickers of a server
 * can have the same name
 */
export function stickerNameError(name: string): string | undefined {
  if (!isValidStickerName(name)) {
    return `The name must have between ${MIN_STICKER_NAME_LENGTH} and ${MAX_STICKER_NAME_LENGTH} characters`
  }
  return undefined
}

/** The error to show for an image before uploading it, or undefined if it can be a sticker */
export function stickerFileError(file: Pick<File, 'type' | 'size'>): string | undefined {
  if (!ALLOWED_STICKER_TYPES.includes(file.type)) {
    return 'The image must be a PNG, GIF, WEBP or JPEG'
  }
  if (file.size > MAX_STICKER_BYTES) {
    return `The image cannot be larger than ${MAX_STICKER_BYTES / 1024} KB`
  }
  return undefined
}

/** A valid name for a new sticker made from the name of its file, like "happy_owl.png" -> "happy owl" */
export function suggestStickerName(fileName: string): string {
  const name = fileName
    .replace(/\.[^.]*$/, '')
    .replace(new RegExp(CONTROL_CHARACTERS, 'g'), ' ')
    .replace(/[_\s]+/g, ' ')
    .trim()
    .slice(0, MAX_STICKER_NAME_LENGTH)
    .trim()
  return name.length < MIN_STICKER_NAME_LENGTH ? FALLBACK_NAME : name
}
