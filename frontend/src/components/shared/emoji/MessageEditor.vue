<script setup lang="ts">
  import {
    getSelectionOffsets,
    needsNormalize,
    render,
    serialize,
    setCaret,
    textOffset,
  } from '@/services/emoji/editorDom'
  import { CUSTOM_EMOJI_TOKEN, toCustomEmojiTokens } from '@/services/emoji/customEmojis'
  import type { CustomEmoji } from '@/types'
  import { onBeforeUnmount, onMounted, ref, watch } from 'vue'

  /**
   * One line of text where the emojis (Unicode and custom ones) are images that are written,
   * deleted and moved over as one character. v-model is the text that is sent: Unicode emojis
   * as text and custom emojis as "<:name:id>". Only plain text can be pasted or dropped
   */
  const {
    modelValue,
    customEmojis = [],
    placeholder = '',
  } = defineProps<{
    modelValue: string
    /** Emojis of the server, to draw their tokens as images */
    customEmojis?: CustomEmoji[]
    placeholder?: string
  }>()

  const emit = defineEmits<{
    (e: 'update:modelValue', value: string): void
    /** After the text changed because the user wrote, deleted, pasted or dropped */
    (e: 'input'): void
    (e: 'keydown', event: KeyboardEvent): void
    (e: 'blur'): void
  }>()

  defineExpose({ focus, caret, replace, insertAtSelection })

  const root = ref<HTMLDivElement>()
  // While an IME composes a character the DOM is left alone
  const composing = ref(false)
  // Last selection inside the editor, kept while the focus is somewhere else (e.g. the picker)
  let lastSelection: { start: number; end: number } | null = null

  function currentText(): string {
    return root.value ? serialize(root.value) : ''
  }

  function emitValue() {
    const text = currentText()
    if (text !== modelValue) emit('update:modelValue', text)
  }

  /** Draws the text again, keeping the caret at the same offset of the text */
  function redraw(text: string, caret: number | null) {
    if (!root.value) return
    render(root.value, text, customEmojis)
    if (caret !== null) setCaret(root.value, Math.min(caret, text.length))
  }

  onMounted(() => {
    redraw(modelValue, null)
    document.addEventListener('selectionchange', saveSelection)
  })
  onBeforeUnmount(() => document.removeEventListener('selectionchange', saveSelection))

  // A new value from outside (sent, or given back after an error) is drawn with the caret at the end
  watch(
    () => modelValue,
    (value) => {
      if (value === currentText()) return
      const focused = document.activeElement === root.value
      redraw(value, focused ? value.length : null)
      lastSelection = { start: value.length, end: value.length }
    }
  )

  // The emojis of the server arrived (or changed): their tokens become images
  watch(
    () => customEmojis,
    () => {
      if (!root.value || composing.value || !needsNormalize(root.value, customEmojis)) return
      const selection = getSelectionOffsets(root.value)
      redraw(currentText(), selection?.start ?? null)
    }
  )

  // Only while the editor has the focus: when it is redrawn without it, the browser moves the old
  // selection to the start, and that is not where the user left the caret
  function saveSelection() {
    if (!root.value || document.activeElement !== root.value) return
    const selection = getSelectionOffsets(root.value)
    if (selection) lastSelection = selection
  }

  function onInput() {
    if (composing.value || !root.value) return
    // Emojis typed with the keyboard of the system become images; anything else the browser
    // added (<br>, <div>, formats) is removed
    if (needsNormalize(root.value, customEmojis)) {
      const selection = getSelectionOffsets(root.value)
      redraw(currentText(), selection?.start ?? null)
    }
    saveSelection()
    emitValue()
    emit('input')
  }

  function onCompositionEnd() {
    composing.value = false
    onInput()
  }

  function onBeforeInput(event: InputEvent) {
    // One line of plain text: no line breaks and no bold, italics...
    if (
      event.inputType === 'insertParagraph' ||
      event.inputType === 'insertLineBreak' ||
      event.inputType.startsWith('format')
    ) {
      event.preventDefault()
    }
  }

  // Copied from this editor: the text with the tokens of the custom emojis, kept in the HTML
  const COPY_ATTRIBUTE = 'data-hootout-text'

  /**
   * The text to write for what was pasted or dropped: the text copied from an editor if it is
   * there, or else the plain text. In one line. ":name:" of an emoji of the server (e.g. copied
   * from a message) is its image; a token of an emoji of another server is ":name:"
   */
  function pastedText(data: DataTransfer | null): string {
    const html = data?.getData('text/html') ?? ''
    const copied = html.includes(COPY_ATTRIBUTE)
      ? new DOMParser()
          .parseFromString(html, 'text/html')
          .querySelector(`[${COPY_ATTRIBUTE}]`)
          ?.getAttribute(COPY_ATTRIBUTE)
      : null
    const text = (copied ?? data?.getData('text/plain') ?? '').replace(/\r\n|\r|\n/g, ' ')
    const known = new Set(customEmojis.map((x) => x.id.toLowerCase()))
    const withoutForeign = text.replace(CUSTOM_EMOJI_TOKEN, (token, name: string, id: string) =>
      known.has(id.toLowerCase()) ? token : `:${name}:`
    )
    return toCustomEmojiTokens(withoutForeign, customEmojis)
  }

  function onPaste(event: ClipboardEvent) {
    event.preventDefault()
    insertAtSelection(pastedText(event.clipboardData))
    emit('input')
  }

  /**
   * Copy and cut put two versions in the clipboard: plain text for other apps (":name:" for the
   * custom emojis), and HTML that keeps the tokens, so pasting here gives the same emojis back
   */
  function onCopy(event: ClipboardEvent, cut = false) {
    if (!root.value || !event.clipboardData) return
    const selection = getSelectionOffsets(root.value)
    if (!selection || selection.start === selection.end) return
    event.preventDefault()
    const text = currentText().slice(selection.start, selection.end)
    const readable = text.replace(CUSTOM_EMOJI_TOKEN, (_, name: string) => `:${name}:`)
    const span = document.createElement('span')
    span.setAttribute(COPY_ATTRIBUTE, text)
    span.textContent = readable
    event.clipboardData.setData('text/plain', readable)
    event.clipboardData.setData('text/html', span.outerHTML)
    if (cut) {
      replace(selection.start, selection.end, '')
      emit('input')
    }
  }

  /**
   * A click on an emoji puts the caret before or after it, by the half that was clicked. The
   * browser does not do it well with images next to each other
   */
  function onMouseDown(event: MouseEvent) {
    if (!root.value || event.button !== 0 || event.shiftKey || event.detail > 1) return
    const emoji = (event.target as Element | null)?.closest?.('.editor-emoji')
    if (!emoji || !root.value.contains(emoji)) return
    event.preventDefault()
    const parent = emoji.parentNode!
    const index = Array.prototype.indexOf.call(parent.childNodes, emoji)
    const rect = emoji.getBoundingClientRect()
    const after = event.clientX > rect.left + rect.width / 2
    const offset = textOffset(root.value, parent, after ? index + 1 : index)
    root.value.focus()
    setCaret(root.value, offset)
    lastSelection = { start: offset, end: offset }
  }

  function onDrop(event: DragEvent) {
    // Only text: images, files or HTML from other pages are not taken
    event.preventDefault()
    const text = pastedText(event.dataTransfer)
    if (!text || !root.value) return
    // Where it was dropped, when the browser can tell; if not, where the caret is
    const range = document.caretRangeFromPoint?.(event.clientX, event.clientY)
    if (range && root.value.contains(range.startContainer)) {
      const offset = textOffset(root.value, range.startContainer, range.startOffset)
      replace(offset, offset, text)
    } else {
      insertAtSelection(text)
    }
    emit('input')
  }

  // ---------- for the parent ----------

  function focus() {
    root.value?.focus()
    if (root.value && lastSelection) setCaret(root.value, lastSelection.end)
  }

  /** Offset of the caret in the text */
  function caret(): number {
    if (!root.value) return modelValue.length
    return getSelectionOffsets(root.value)?.end ?? lastSelection?.end ?? currentText().length
  }

  /**
   * Replaces text[start, end) with text and leaves the caret after it, in the editor, which gets
   * the focus (back from the picker, for example), so the caret can be seen and writing goes there
   */
  function replace(start: number, end: number, text: string) {
    const value = currentText()
    const next = value.slice(0, start) + text + value.slice(end)
    const caretAt = start + text.length
    redraw(next, null)
    lastSelection = { start: caretAt, end: caretAt }
    root.value?.focus()
    if (root.value) setCaret(root.value, caretAt)
    emitValue()
  }

  /** Writes text where the selection was, also when the focus went to the picker */
  function insertAtSelection(text: string) {
    const focused = !!root.value && document.activeElement === root.value
    const selection = (focused && getSelectionOffsets(root.value!)) ||
      lastSelection || { start: currentText().length, end: currentText().length }
    replace(selection.start, selection.end, text)
  }
</script>

<template>
  <div
    ref="root"
    contenteditable="true"
    role="textbox"
    aria-multiline="false"
    spellcheck="true"
    class="message-editor"
    :class="{ 'message-editor-empty': modelValue === '' }"
    :data-placeholder="placeholder"
    @beforeinput="onBeforeInput"
    @input="onInput"
    @compositionstart="composing = true"
    @compositionend="onCompositionEnd"
    @paste="onPaste"
    @copy="onCopy($event)"
    @cut="onCopy($event, true)"
    @mousedown="onMouseDown"
    @drop="onDrop"
    @dragstart.prevent
    @keydown="emit('keydown', $event)"
    @blur="emit('blur')"
  ></div>
</template>

<style>
  /* One line that scrolls sideways, like an input. "pre" keeps the spaces as spaces */
  .message-editor {
    position: relative;
    outline: none;
    white-space: pre;
    overflow-x: auto;
    overflow-y: hidden;
    scrollbar-width: none;
    cursor: text;
  }

  .message-editor-empty::before {
    position: absolute;
    content: attr(data-placeholder);
    opacity: 0.6;
    pointer-events: none;
    overflow: hidden;
    text-overflow: ellipsis;
    max-width: 100%;
  }

  .message-editor .editor-emoji {
    margin: 0 1px;
  }
</style>
