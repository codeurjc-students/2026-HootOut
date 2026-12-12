import { getSelectionOffsets, serialize, setCaret } from '@/services/emoji/editorDom'

/**
 * What the browser does when the user writes in the message editor (jsdom has no editing):
 * the editor gets the text as one text node, the focus, the caret and an input event.
 * Emojis and tokens in the text are turned into images by the editor itself
 */
export function typeInEditor(editor: Element, text: string, caret = text.length) {
  const el = editor as HTMLElement
  el.focus()
  el.replaceChildren(document.createTextNode(text))
  setCaret(el, caret)
  el.dispatchEvent(new InputEvent('input', { bubbles: true }))
}

/** The text of the editor, as it is sent */
export function editorValue(editor: Element): string {
  return serialize(editor)
}

/** Where the caret is, as an offset of that text */
export function editorCaret(editor: Element): number | undefined {
  return getSelectionOffsets(editor as HTMLElement)?.end
}
