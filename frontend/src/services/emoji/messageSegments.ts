export type MessageSegment = { type: 'text'; text: string } | { type: 'emoji'; emoji: string }

// Every recommended emoji, including skin tones, ZWJ sequences, flags and keycaps.
// Built with the constructor: the "v" flag needs ES2024
const EMOJI = new RegExp('\\p{RGI_Emoji}', 'gv')

/** Splits a message into text and Unicode emojis, in order */
export function splitMessage(content: string): MessageSegment[] {
  const segments: MessageSegment[] = []
  let last = 0
  for (const match of content.matchAll(EMOJI)) {
    const index = match.index ?? 0
    // Digits, # and * are RGI_Emoji only with the keycap; a plain "1" is never matched
    if (index > last) segments.push({ type: 'text', text: content.slice(last, index) })
    segments.push({ type: 'emoji', emoji: match[0] })
    last = index + match[0].length
  }
  if (last < content.length) segments.push({ type: 'text', text: content.slice(last) })
  return segments
}
