import { describe, it, expect, vi, beforeEach } from 'vitest'
import { mount, flushPromises, type VueWrapper } from '@vue/test-utils'
import EmojiPicker from '@/components/shared/emoji/EmojiPicker.vue'
import { emojiGroups } from '@/test-utils/emojis'

const mocks = vi.hoisted(() => ({ getEmojiGroups: vi.fn() }))
vi.mock('@/services/emoji/EmojiService', async (importOriginal) => {
  const original = await importOriginal<typeof import('@/services/emoji/EmojiService')>()
  return { ...original, default: { getEmojiGroups: mocks.getEmojiGroups } }
})

const KEY = 'hootout.recentEmojis'

async function mountPicker() {
  const wrapper = mount(EmojiPicker, { attachTo: document.body })
  await flushPromises()
  return wrapper
}

const tabs = (wrapper: VueWrapper) => wrapper.findAll('[role="tab"]')
const options = (wrapper: VueWrapper) => wrapper.findAll('.emoji-option')
// Each emoji is an image whose alt is the emoji itself
const optionTexts = (wrapper: VueWrapper) =>
  options(wrapper).map((x) => x.find('img').attributes('alt'))
const search = (wrapper: VueWrapper) => wrapper.find<HTMLInputElement>('#emoji-search')

describe('EmojiPicker.vue', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    localStorage.clear()
    document.body.innerHTML = ''
    mocks.getEmojiGroups.mockResolvedValue(emojiGroups())
  })

  it('shows a loading message until the emojis arrive', async () => {
    let resolve!: (value: unknown) => void
    mocks.getEmojiGroups.mockReturnValueOnce(new Promise((res) => (resolve = res)))
    const wrapper = mount(EmojiPicker)

    expect(wrapper.text()).toContain('Loading emojis...')

    resolve(emojiGroups())
    await flushPromises()
    expect(wrapper.text()).not.toContain('Loading emojis...')
  })

  it('focuses the search box when it opens', async () => {
    const wrapper = await mountPicker()

    expect(document.activeElement).toBe(search(wrapper).element)
  })

  it('shows a tab per group and, with nothing used yet, the first group', async () => {
    const wrapper = await mountPicker()

    expect(tabs(wrapper).map((x) => x.attributes('aria-label'))).toEqual([
      'Smileys & Emotion',
      'People & Body',
      'Animals & Nature',
    ])
    expect(tabs(wrapper)[0]!.attributes('aria-selected')).toBe('true')
    expect(optionTexts(wrapper)).toEqual(['😀', '😄', '😂', '🙂'])
  })

  it('labels each emoji with its name and its shortcode', async () => {
    const wrapper = await mountPicker()

    const first = options(wrapper)[0]!
    expect(first.attributes('aria-label')).toBe('grinning face')
    expect(first.attributes('title')).toBe(':grinning_face:')
  })

  it('shows the emojis of the tab that is clicked', async () => {
    const wrapper = await mountPicker()

    await tabs(wrapper)[1]!.trigger('click')

    expect(optionTexts(wrapper)).toEqual(['👋', '👍', '👨‍👩‍👧'])
    expect(wrapper.text()).toContain('People & Body')
  })

  it('emits the emoji that is clicked and saves it as recent', async () => {
    const wrapper = await mountPicker()

    await options(wrapper)[2]!.trigger('click')

    expect(wrapper.emitted('select')).toEqual([
      [{ emoji: '😂', name: 'face with tears of joy', shortcode: 'face_with_tears_of_joy' }],
    ])
    expect(JSON.parse(localStorage.getItem(KEY)!)).toEqual(['😂'])
  })

  it('opens on the recent tab, last used first, when emojis were used before', async () => {
    localStorage.setItem(KEY, JSON.stringify(['🐶', '👍']))
    const wrapper = await mountPicker()

    expect(tabs(wrapper)[0]!.attributes('aria-label')).toBe('Recently used')
    expect(tabs(wrapper)[0]!.attributes('aria-selected')).toBe('true')
    expect(optionTexts(wrapper)).toEqual(['🐶', '👍'])
  })

  it('leaves out recent emojis that are not in the data any more', async () => {
    localStorage.setItem(KEY, JSON.stringify(['🦖', '👍']))
    const wrapper = await mountPicker()

    expect(optionTexts(wrapper)).toEqual(['👍'])
  })

  it('shows the results of the search instead of the tab', async () => {
    const wrapper = await mountPicker()

    await search(wrapper).setValue('thumbs')

    expect(optionTexts(wrapper)).toEqual(['👍'])
    expect(wrapper.text()).toContain('Search results')
    expect(tabs(wrapper).every((x) => x.attributes('aria-selected') === 'false')).toBe(true)
  })

  it('says so when the search finds nothing', async () => {
    const wrapper = await mountPicker()

    await search(wrapper).setValue('zzzz')

    expect(options(wrapper)).toHaveLength(0)
    expect(wrapper.text()).toContain('No emojis found')
  })

  it('clicking a tab clears the search', async () => {
    const wrapper = await mountPicker()
    await search(wrapper).setValue('thumbs')

    await tabs(wrapper)[2]!.trigger('click')

    expect(search(wrapper).element.value).toBe('')
    expect(optionTexts(wrapper)).toEqual(['🐶'])
  })

  it('goes back to the top of the list when another group is clicked', async () => {
    const wrapper = await mountPicker()
    const scroller = wrapper.find<HTMLElement>('.emoji-scroller').element
    scroller.scrollTop = 200

    await tabs(wrapper)[1]!.trigger('click')

    expect(scroller.scrollTop).toBe(0)
  })

  it('goes back to the top of the list when the search changes', async () => {
    const wrapper = await mountPicker()
    const scroller = wrapper.find<HTMLElement>('.emoji-scroller').element
    scroller.scrollTop = 200

    await search(wrapper).setValue('face')

    expect(scroller.scrollTop).toBe(0)
  })

  it('emits close when Escape is pressed', async () => {
    const wrapper = await mountPicker()

    await search(wrapper).trigger('keydown', { key: 'Escape' })

    expect(wrapper.emitted('close')).toHaveLength(1)
  })

  it('shows an error and loads again with Try again', async () => {
    mocks.getEmojiGroups.mockRejectedValueOnce(new Error('network'))
    const wrapper = await mountPicker()

    expect(wrapper.text()).toContain('The emojis could not be loaded.')

    await wrapper.find('button').trigger('click')
    await flushPromises()

    expect(mocks.getEmojiGroups).toHaveBeenCalledTimes(2)
    expect(optionTexts(wrapper)).toEqual(['😀', '😄', '😂', '🙂'])
  })

  describe('custom emojis of the server', () => {
    const OWL = { id: 'e1', name: 'owl', url: 'https://media.test/owl.png' }
    const PARTY = { id: 'e2', name: 'party_owl', url: 'https://media.test/party.png' }

    async function mountWithServer(customEmojis = [OWL, PARTY]) {
      const wrapper = mount(EmojiPicker, {
        props: { customEmojis, serverName: 'Owls' },
        attachTo: document.body,
      })
      await flushPromises()
      return wrapper
    }

    const customOptions = (wrapper: VueWrapper) => wrapper.findAll('.custom-emoji-option')

    it('has a tab with the name of the server before the groups, open when nothing was used', async () => {
      const wrapper = await mountWithServer()

      const first = tabs(wrapper)[0]!
      expect(first.classes()).toContain('server-emoji-tab')
      expect(first.attributes('aria-label')).toBe('Owls')
      expect(first.attributes('aria-selected')).toBe('true')
      expect(first.find('img').attributes('src')).toBe('https://media.test/owl.png')
      expect(wrapper.text()).toContain('Owls')
      expect(customOptions(wrapper).map((x) => x.find('img').attributes('alt'))).toEqual([
        ':owl:',
        ':party_owl:',
      ])
    })

    it('labels each custom emoji with ":name:"', async () => {
      const wrapper = await mountWithServer()

      expect(customOptions(wrapper)[0]!.attributes('aria-label')).toBe('owl')
      expect(customOptions(wrapper)[0]!.attributes('title')).toBe(':owl:')
    })

    it('emits the custom emoji as ":name:" and does not save it as recent', async () => {
      const wrapper = await mountWithServer()

      await customOptions(wrapper)[1]!.trigger('click')

      expect(wrapper.emitted('select')).toEqual([
        [
          {
            emoji: ':party_owl:',
            name: 'party_owl',
            shortcode: 'party_owl',
            custom: { id: 'e2', url: 'https://media.test/party.png' },
          },
        ],
      ])
      expect(localStorage.getItem(KEY)).toBeNull()
    })

    it('opens the recent emojis first when there are some', async () => {
      localStorage.setItem(KEY, JSON.stringify(['😂']))

      const wrapper = await mountWithServer()

      expect(tabs(wrapper)[0]!.attributes('aria-label')).toBe('Recently used')
      expect(tabs(wrapper)[0]!.attributes('aria-selected')).toBe('true')
      expect(tabs(wrapper)[1]!.attributes('aria-label')).toBe('Owls')
    })

    it('finds the custom emojis first when searching', async () => {
      const wrapper = await mountWithServer([
        { id: 'e3', name: 'grinning_owl', url: 'https://media.test/g.png' },
      ])

      await search(wrapper).setValue('grin')

      const alts = options(wrapper).map((x) => x.find('img').attributes('alt'))
      expect(alts[0]).toBe(':grinning_owl:')
      expect(alts.slice(1)).toContain('😀')
    })

    it('has no server tab without custom emojis (a direct conversation)', async () => {
      const wrapper = await mountWithServer([])

      expect(wrapper.find('.server-emoji-tab').exists()).toBe(false)
    })

    it('leaves the server tab when its last emoji is deleted', async () => {
      const wrapper = await mountWithServer([OWL])

      await wrapper.setProps({ customEmojis: [] })

      expect(wrapper.find('.server-emoji-tab').exists()).toBe(false)
      expect(tabs(wrapper)[0]!.attributes('aria-selected')).toBe('true')
      expect(optionTexts(wrapper)).toEqual(['😀', '😄', '😂', '🙂'])
    })
  })
})
