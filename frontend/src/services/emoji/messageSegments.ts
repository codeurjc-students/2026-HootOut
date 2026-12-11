import { CUSTOM_EMOJI_TOKEN } from './customEmojis'

export type MessageSegment =
  | { type: 'text'; text: string }
  | { type: 'emoji'; emoji: string }
  | { type: 'custom'; id: string; name: string }

// Every recommended emoji, including skin tones, ZWJ sequences, flags and keycaps.
// Built with the constructor: the "v" flag needs ES2024
const EMOJI = new RegExp('\\p{RGI_Emoji}', 'gv')

/** Splits text into text and Unicode emojis, in order */
function splitUnicode(content: string, segments: MessageSegment[]) {
  let last = 0
  for (const match of content.matchAll(EMOJI)) {
    const index = match.index ?? 0
    // Digits, # and * are RGI_Emoji only with the keycap; a plain "1" is never matched
    if (index > last) segments.push({ type: 'text', text: content.slice(last, index) })
    segments.push({ type: 'emoji', emoji: match[0] })
    last = index + match[0].length
  }
  if (last < content.length) segments.push({ type: 'text', text: content.slice(last) })
}

/** Splits a message into text, Unicode emojis and custom emojis (<:name:id>), in order */
export function splitMessage(content: string): MessageSegment[] {
  const segments: MessageSegment[] = []
  let last = 0
  for (const match of content.matchAll(CUSTOM_EMOJI_TOKEN)) {
    const index = match.index ?? 0
    if (index > last) splitUnicode(content.slice(last, index), segments)
    segments.push({ type: 'custom', name: match[1]!, id: match[2]!.toLowerCase() })
    last = index + match[0].length
  }
  if (last < content.length) splitUnicode(content.slice(last), segments)

  // Text pieces next to each other are joined
  return segments.reduce<MessageSegment[]>((result, segment) => {
    const previous = result.at(-1)
    if (segment.type === 'text' && previous?.type === 'text') previous.text += segment.text
    else result.push(segment)
    return result
  }, [])
}
