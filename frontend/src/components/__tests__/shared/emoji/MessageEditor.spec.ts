import { describe, it, expect, afterEach } from 'vitest'
import { mount, type VueWrapper } from '@vue/test-utils'
import { nextTick } from 'vue'
import MessageEditor from '@/components/shared/emoji/MessageEditor.vue'
import { editorCaret, editorValue, typeInEditor } from '@/test-utils/messageEditor'
import { setCaret } from '@/services/emoji/editorDom'
import type { CustomEmoji } from '@/types'

const OWL: CustomEmoji = {
  id: '0193a3c4-5b6e-7c8d-9e0f-1a2b3c4d5e6f',
  name: 'owl',
  url: 'https://media.test/owl.png',
}
const OWL_TOKEN = `<:owl:${OWL.id}>`

type Editor = VueWrapper<InstanceType<typeof MessageEditor>>
const mounted: Editor[] = []

// With v-model: the prop follows what the editor emits, as in the parent
function mountEditor(modelValue = '', customEmojis: CustomEmoji[] = [OWL]): Editor {
  const wrapper: Editor = mount(MessageEditor, {
    attachTo: document.body,
    props: {
      modelValue,
      customEmojis,
      placeholder: 'Write a message',
      'onUpdate:modelValue': (value: string) => wrapper.setProps({ modelValue: value }),
    },
  })
  mounted.push(wrapper)
  return wrapper
}

const el = (wrapper: Editor) => wrapper.element as HTMLElement
const lastValue = (wrapper: Editor) => wrapper.emitted<[string]>('update:modelValue')?.at(-1)?.[0]
const images = (wrapper: Editor) => Array.from(el(wrapper).querySelectorAll('img'))

function clipboard(text: string, html = '') {
  return {
    getData: (type: string) => (type === 'text/plain' ? text : type === 'text/html' ? html : ''),
  }
}

function paste(wrapper: Editor, text: string, html = '') {
  const event = new Event('paste', { bubbles: true, cancelable: true })
  Object.defineProperty(event, 'clipboardData', { value: clipboard(text, html) })
  el(wrapper).dispatchEvent(event)
  return event
}

function beforeInput(wrapper: Editor, inputType: string) {
  const event = new InputEvent('beforeinput', { inputType, bubbles: true, cancelable: true })
  el(wrapper).dispatchEvent(event)
  return event
}

describe('MessageEditor.vue', () => {
  afterEach(() => {
    mounted.splice(0).forEach((x) => x.unmount())
    document.getSelection()?.removeAllRanges()
  })

  describe('drawing', () => {
    it('is a labelled one line textbox with a placeholder while it is empty', async () => {
      const wrapper = mountEditor()

      expect(el(wrapper).getAttribute('contenteditable')).toBe('true')
      expect(el(wrapper).getAttribute('role')).toBe('textbox')
      expect(el(wrapper).getAttribute('aria-multiline')).toBe('false')
      expect(el(wrapper).dataset.placeholder).toBe('Write a message')
      expect(el(wrapper).classList).toContain('message-editor-empty')

      typeInEditor(el(wrapper), 'hi')
      await nextTick()
      expect(el(wrapper).classList).not.toContain('message-editor-empty')
    })

    it('draws the initial text with the emojis as images', () => {
      const wrapper = mountEditor(`hi 👋 ${OWL_TOKEN}`)

      expect(images(wrapper).map((x) => x.alt)).toEqual(['👋', ':owl:'])
      expect(editorValue(el(wrapper))).toBe(`hi 👋 ${OWL_TOKEN}`)
    })

    it('draws a new value from outside, e.g. empty after sending', async () => {
      const wrapper = mountEditor('old 😀')

      await wrapper.setProps({ modelValue: `back ${OWL_TOKEN}` })

      expect(editorValue(el(wrapper))).toBe(`back ${OWL_TOKEN}`)
      expect(images(wrapper).map((x) => x.alt)).toEqual([':owl:'])

      await wrapper.setProps({ modelValue: '' })
      expect(el(wrapper).childNodes).toHaveLength(0)
    })

    it('draws the tokens as images when the emojis of the server arrive', async () => {
      const wrapper = mountEditor(`hi ${OWL_TOKEN}`, [])
      expect(images(wrapper)).toHaveLength(0)

      await wrapper.setProps({ customEmojis: [OWL] })

      expect(images(wrapper).map((x) => x.alt)).toEqual([':owl:'])
      expect(editorValue(el(wrapper))).toBe(`hi ${OWL_TOKEN}`)
    })
  })

  describe('writing', () => {
    it('emits the text and an input event when the user writes', () => {
      const wrapper = mountEditor()

      typeInEditor(el(wrapper), 'hello')

      expect(lastValue(wrapper)).toBe('hello')
      expect(wrapper.emitted('input')).toHaveLength(1)
    })

    it('an emoji written with the keyboard of the system becomes an image, keeping the caret', () => {
      const wrapper = mountEditor()

      typeInEditor(el(wrapper), 'a😀b', 3)

      expect(images(wrapper).map((x) => x.alt)).toEqual(['😀'])
      expect(lastValue(wrapper)).toBe('a😀b')
      expect(editorCaret(el(wrapper))).toBe(3)
    })

    it('deleting an emoji image deletes the whole emoji', async () => {
      const wrapper = mountEditor('a👨‍👩‍👧b')

      // What Backspace after the image does in the browser
      images(wrapper)[0]!.remove()
      el(wrapper).dispatchEvent(new InputEvent('input', { bubbles: true }))

      expect(lastValue(wrapper)).toBe('ab')
    })

    it('leaves the DOM alone while an IME composes a character', () => {
      const wrapper = mountEditor()
      el(wrapper).dispatchEvent(new CompositionEvent('compositionstart'))

      typeInEditor(el(wrapper), 'にほ😀')
      expect(images(wrapper)).toHaveLength(0)
      expect(wrapper.emitted('input')).toBeUndefined()

      el(wrapper).dispatchEvent(new CompositionEvent('compositionend'))
      expect(images(wrapper)).toHaveLength(1)
      expect(lastValue(wrapper)).toBe('にほ😀')
      expect(wrapper.emitted('input')).toHaveLength(1)
    })

    it.each(['insertParagraph', 'insertLineBreak', 'formatBold', 'formatItalic'])(
      'does not let the browser do %s',
      (inputType) => {
        const wrapper = mountEditor()

        expect(beforeInput(wrapper, inputType).defaultPrevented).toBe(true)
      }
    )

    it('lets the browser insert and delete text', () => {
      const wrapper = mountEditor()

      expect(beforeInput(wrapper, 'insertText').defaultPrevented).toBe(false)
      expect(beforeInput(wrapper, 'deleteContentBackward').defaultPrevented).toBe(false)
    })

    it('removes what the browser adds, like a <br>', () => {
      const wrapper = mountEditor()
      el(wrapper).replaceChildren(document.createTextNode('hi'), document.createElement('br'))

      el(wrapper).dispatchEvent(new InputEvent('input', { bubbles: true }))

      expect(el(wrapper).querySelector('br')).toBeNull()
      expect(lastValue(wrapper)).toBe('hi')
    })
  })

  describe('paste and drop', () => {
    it('pastes only the plain text, in one line, where the caret is', () => {
      const wrapper = mountEditor('ab')
      el(wrapper).focus()
      typeInEditor(el(wrapper), 'ab', 1)

      const event = paste(wrapper, 'one\ntwo 😀', '<b>one</b><img src="x.png">')

      expect(event.defaultPrevented).toBe(true)
      expect(lastValue(wrapper)).toBe('aone two 😀b')
      expect(el(wrapper).querySelector('b')).toBeNull()
      expect(images(wrapper).map((x) => x.alt)).toEqual(['😀'])
      expect(editorCaret(el(wrapper))).toBe('aone two 😀'.length)
      expect(wrapper.emitted('input')!.length).toBeGreaterThan(0)
    })

    it('pastes a token of an emoji of the server as its image', () => {
      const wrapper = mountEditor()
      el(wrapper).focus()

      paste(wrapper, `look ${OWL_TOKEN}`)

      expect(images(wrapper).map((x) => x.alt)).toEqual([':owl:'])
    })

    it('replaces the selected text', () => {
      const wrapper = mountEditor('hello world')
      el(wrapper).focus()
      const text = el(wrapper).firstChild!
      document.getSelection()!.setBaseAndExtent(text, 0, text, 5)

      paste(wrapper, 'bye')

      expect(lastValue(wrapper)).toBe('bye world')
    })

    it('a drop only takes plain text', () => {
      const wrapper = mountEditor()
      typeInEditor(el(wrapper), 'a')
      const files = new Event('drop', { bubbles: true, cancelable: true })
      Object.defineProperty(files, 'dataTransfer', { value: clipboard('') })
      el(wrapper).dispatchEvent(files)
      expect(files.defaultPrevented).toBe(true)
      expect(editorValue(el(wrapper))).toBe('a')

      const text = new Event('drop', { bubbles: true, cancelable: true })
      Object.defineProperty(text, 'dataTransfer', { value: clipboard(' dropped') })
      el(wrapper).dispatchEvent(text)
      expect(lastValue(wrapper)).toBe('a dropped')
    })
  })

  describe('copy, cut and paste of emojis', () => {
    // A DataTransfer that keeps what is set, as the clipboard does
    function transfer(initial: Record<string, string> = {}) {
      const data = new Map(Object.entries(initial))
      return {
        getData: (type: string) => data.get(type) ?? '',
        setData: (type: string, value: string) => data.set(type, value),
        data,
      }
    }

    function clipboardEvent(type: 'copy' | 'cut' | 'paste', data: ReturnType<typeof transfer>) {
      const event = new Event(type, { bubbles: true, cancelable: true })
      Object.defineProperty(event, 'clipboardData', { value: data })
      return event
    }

    function select(wrapper: Editor, start: number, end: number) {
      el(wrapper).focus()
      setCaret(el(wrapper), start)
      const from = document.getSelection()!.getRangeAt(0)
      setCaret(el(wrapper), end)
      const to = document.getSelection()!.getRangeAt(0)
      document
        .getSelection()!
        .setBaseAndExtent(from.startContainer, from.startOffset, to.startContainer, to.startOffset)
    }

    it('copies the names for other apps and the tokens for this editor', () => {
      const text = `hi 😀 ${OWL_TOKEN} bye`
      const wrapper = mountEditor(text)
      select(wrapper, 0, text.length - 4)
      const data = transfer()

      const event = clipboardEvent('copy', data)
      el(wrapper).dispatchEvent(event)

      expect(event.defaultPrevented).toBe(true)
      expect(data.data.get('text/plain')).toBe('hi 😀 :owl:')
      expect(data.data.get('text/html')).toContain(`data-hootout-text="hi 😀 ${OWL_TOKEN}"`)
      expect(lastValue(wrapper)).toBeUndefined()
    })

    it('without a selection the browser copies as usual', () => {
      const wrapper = mountEditor('abc')
      el(wrapper).focus()
      setCaret(el(wrapper), 1)

      const event = clipboardEvent('copy', transfer())
      el(wrapper).dispatchEvent(event)

      expect(event.defaultPrevented).toBe(false)
    })

    it('cut copies and deletes the selection', () => {
      const wrapper = mountEditor(`a ${OWL_TOKEN} b`)
      select(wrapper, 2, 2 + OWL_TOKEN.length)
      const data = transfer()

      el(wrapper).dispatchEvent(clipboardEvent('cut', data))

      expect(data.data.get('text/plain')).toBe(':owl:')
      expect(lastValue(wrapper)).toBe('a  b')
      expect(images(wrapper)).toHaveLength(0)
    })

    it('pasting what was copied in an editor gives the same emojis back', () => {
      const copied = transfer()
      const source = mountEditor(`x ${OWL_TOKEN}`)
      select(source, 0, 2 + OWL_TOKEN.length)
      el(source).dispatchEvent(clipboardEvent('copy', copied))

      const wrapper = mountEditor()
      el(wrapper).focus()
      el(wrapper).dispatchEvent(clipboardEvent('paste', copied))

      expect(lastValue(wrapper)).toBe(`x ${OWL_TOKEN}`)
      expect(images(wrapper).map((x) => x.alt)).toEqual([':owl:'])
    })

    it('":name:" of an emoji of the server, e.g. copied from a message, is pasted as its image', () => {
      const wrapper = mountEditor()
      el(wrapper).focus()

      el(wrapper).dispatchEvent(
        clipboardEvent('paste', transfer({ 'text/plain': 'look :owl: and :cat:' }))
      )

      expect(lastValue(wrapper)).toBe(`look ${OWL_TOKEN} and :cat:`)
    })

    it('an emoji of another server is pasted as ":name:"', () => {
      const foreign = '<:other:0193a3c4-5b6e-7c8d-9e0f-000000000000>'
      const wrapper = mountEditor()
      el(wrapper).focus()

      el(wrapper).dispatchEvent(
        clipboardEvent(
          'paste',
          transfer({
            'text/plain': ':other:',
            'text/html': `<span data-hootout-text="hi ${foreign}">hi :other:</span>`,
          })
        )
      )

      expect(lastValue(wrapper)).toBe('hi :other:')
    })
  })

  describe('clicks on emojis', () => {
    // jsdom has no layout: each emoji is 20px wide, one after the other
    function layout(wrapper: Editor) {
      images(wrapper).forEach((img, i) => {
        img.getBoundingClientRect = () =>
          ({ left: 100 + i * 20, right: 120 + i * 20, width: 20, top: 0, height: 20 }) as DOMRect
      })
    }

    function clickOn(img: Element, clientX: number) {
      const event = new MouseEvent('mousedown', {
        bubbles: true,
        cancelable: true,
        button: 0,
        detail: 1,
        clientX,
      })
      img.dispatchEvent(event)
      return event
    }

    it('a click on the right half of an emoji puts the caret after it', () => {
      const wrapper = mountEditor('a😀🎉b')
      layout(wrapper)

      const event = clickOn(images(wrapper)[0]!, 115)

      expect(event.defaultPrevented).toBe(true)
      expect(document.activeElement).toBe(el(wrapper))
      expect(editorCaret(el(wrapper))).toBe(3)
    })

    it('a click on the left half of an emoji puts the caret before it', () => {
      const wrapper = mountEditor('a😀🎉b')
      layout(wrapper)

      clickOn(images(wrapper)[1]!, 122)

      expect(editorCaret(el(wrapper))).toBe(3)
      clickOn(images(wrapper)[0]!, 101)
      expect(editorCaret(el(wrapper))).toBe(1)
    })

    it('a double click or a click with Shift is left to the browser', () => {
      const wrapper = mountEditor('a😀b')
      layout(wrapper)
      const img = images(wrapper)[0]!

      const double = new MouseEvent('mousedown', { bubbles: true, cancelable: true, detail: 2 })
      img.dispatchEvent(double)
      const shift = new MouseEvent('mousedown', {
        bubbles: true,
        cancelable: true,
        detail: 1,
        shiftKey: true,
      })
      img.dispatchEvent(shift)

      expect(double.defaultPrevented).toBe(false)
      expect(shift.defaultPrevented).toBe(false)
    })
  })

  describe('for the parent', () => {
    it('replace changes part of the text and leaves the caret after it', () => {
      const wrapper = mountEditor()
      typeInEditor(el(wrapper), 'hi :ow there', 6)

      wrapper.vm.replace(3, 6, OWL_TOKEN)

      expect(lastValue(wrapper)).toBe(`hi ${OWL_TOKEN} there`)
      expect(images(wrapper).map((x) => x.alt)).toEqual([':owl:'])
      expect(editorCaret(el(wrapper))).toBe(3 + OWL_TOKEN.length)
      expect(wrapper.vm.caret()).toBe(3 + OWL_TOKEN.length)
    })

    it('inserts where the caret was when the focus went somewhere else, and takes the focus back', () => {
      const wrapper = mountEditor()
      typeInEditor(el(wrapper), 'hello world', 5)
      const outside = document.createElement('input')
      document.body.appendChild(outside)
      outside.focus()
      // When the editor is redrawn without the focus, the browser moves its selection to the
      // start: that must not count as where the user left the caret
      setCaret(el(wrapper), 0)

      wrapper.vm.insertAtSelection('😀')
      expect(lastValue(wrapper)).toBe('hello😀 world')
      // The caret can be seen in the editor, after the emoji
      expect(document.activeElement).toBe(el(wrapper))
      expect(editorCaret(el(wrapper))).toBe(7)

      // A second one, from the picker again, goes after the first
      outside.focus()
      wrapper.vm.insertAtSelection('🎉')
      expect(lastValue(wrapper)).toBe('hello😀🎉 world')
      expect(editorCaret(el(wrapper))).toBe(9)
      outside.remove()
    })

    it('without a caret yet, inserts at the end', () => {
      const wrapper = mountEditor('abc')

      wrapper.vm.insertAtSelection('!')

      expect(lastValue(wrapper)).toBe('abc!')
    })
  })
})
