export interface TextEdit {
  value: string
  /** Where the caret goes after the edit */
  caret: number
}

/** Inserts text at the caret, replacing the selection if there is one */
export function insertAtCaret(
  value: string,
  text: string,
  selectionStart: number | null,
  selectionEnd: number | null
): TextEdit {
  const start = selectionStart ?? value.length
  const end = selectionEnd ?? start
  return { value: value.slice(0, start) + text + value.slice(end), caret: start + text.length }
}

export interface ShortcodeQuery {
  /** Text after the colon: "smi" for ":smi" */
  query: string
  /** Index of the colon */
  start: number
}

// ":" then 2 or more shortcode characters, ending at the caret. The ":" can follow text or an
// emoji ("abc:dog", "😀:dog"), but not a digit (a time, "10:30") nor be one of the colons of a
// custom emoji token ("<:owl:id>")
const OPEN_SHORTCODE = /(?<![<0-9]|<:[a-z0-9_]+):([a-z0-9_+-]{2,})$/i

/** The shortcode being written just before the caret, if any */
export function getShortcodeQuery(value: string, caret: number): ShortcodeQuery | null {
  const match = OPEN_SHORTCODE.exec(value.slice(0, caret))
  if (!match) return null
  const query = match[1]!
  return { query, start: caret - query.length - 1 }
}

// The same, with the closing ":" just before the caret
const CLOSED_SHORTCODE = /(?<![<0-9]|<:[a-z0-9_]+):([a-z0-9_+-]{2,}):$/i

/** A complete ":shortcode:" just before the caret, if any */
export function getClosedShortcode(value: string, caret: number): ShortcodeQuery | null {
  const match = CLOSED_SHORTCODE.exec(value.slice(0, caret))
  if (!match) return null
  const query = match[1]!
  return { query, start: caret - query.length - 2 }
}

/** Replaces value[start, end) with text */
export function replaceRange(value: string, start: number, end: number, text: string): TextEdit {
  return { value: value.slice(0, start) + text + value.slice(end), caret: start + text.length }
}
