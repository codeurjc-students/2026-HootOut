import { describe, it, expect, vi, beforeEach } from 'vitest'
import { emojiGroups } from '@/test-utils/emojis'

describe('EmojiService', () => {
  describe('mapEmojiGroups', () => {
    it('maps each group with its emojis, its first emoji as icon and the slug as shortcode', async () => {
      const { mapEmojiGroups } = await import('@/services/emoji/EmojiService')

      const result = mapEmojiGroups([
        {
          name: 'Animals & Nature',
          slug: 'animals_nature',
          emojis: [
            { emoji: '🐶', name: 'dog face', slug: 'dog_face', emoji_version: '0.6' },
            { emoji: '🐱', name: 'cat face', slug: 'cat_face', emoji_version: '0.6' },
          ],
        },
      ])

      expect(result).toEqual([
        {
          id: 'animals_nature',
          name: 'Animals & Nature',
          icon: '🐶',
          emojis: [
            { emoji: '🐶', name: 'dog face', shortcode: 'dog_face' },
            { emoji: '🐱', name: 'cat face', shortcode: 'cat_face' },
          ],
        },
      ])
    })

    it('leaves out emojis newer than the max version, and groups left empty', async () => {
      const { mapEmojiGroups } = await import('@/services/emoji/EmojiService')

      const result = mapEmojiGroups(
        [
          {
            name: 'Smileys',
            slug: 'smileys',
            emojis: [
              { emoji: '😀', name: 'grinning face', slug: 'grinning_face', emoji_version: '1.0' },
              {
                emoji: '🫩',
                name: 'face with bags',
                slug: 'face_with_bags',
                emoji_version: '16.0',
              },
            ],
          },
          {
            name: 'New',
            slug: 'new',
            emojis: [{ emoji: '🫟', name: 'splatter', slug: 'splatter', emoji_version: '16.0' }],
          },
        ],
        15.1
      )

      expect(result).toHaveLength(1)
      expect(result[0]!.emojis.map((x) => x.shortcode)).toEqual(['grinning_face'])
    })
  })

  describe('searchEmojis', () => {
    it('returns nothing for an empty query', async () => {
      const { searchEmojis } = await import('@/services/emoji/EmojiService')

      expect(searchEmojis(emojiGroups(), '   ')).toEqual([])
    })

    it('puts shortcodes that start with the query before those that contain it', async () => {
      const { searchEmojis } = await import('@/services/emoji/EmojiService')

      const result = searchEmojis(emojiGroups(), 'face').map((x) => x.emoji)

      expect(result).toEqual(['😂', '😀', '😄', '🙂', '🐶'])
    })

    it('ignores case and the colons around the query', async () => {
      const { searchEmojis } = await import('@/services/emoji/EmojiService')

      expect(searchEmojis(emojiGroups(), ':THUMBS:').map((x) => x.emoji)).toEqual(['👍'])
    })

    it('also searches the readable name', async () => {
      const { searchEmojis } = await import('@/services/emoji/EmojiService')

      expect(searchEmojis(emojiGroups(), 'man, woman').map((x) => x.emoji)).toEqual(['👨‍👩‍👧'])
    })

    it('returns at most the limit', async () => {
      const { searchEmojis } = await import('@/services/emoji/EmojiService')

      expect(searchEmojis(emojiGroups(), 'face', 2)).toHaveLength(2)
    })
  })

  describe('findByShortcode', () => {
    it('finds the emoji with exactly that shortcode, ignoring case', async () => {
      const { findByShortcode } = await import('@/services/emoji/EmojiService')

      expect(findByShortcode(emojiGroups(), 'Dog_Face')?.emoji).toBe('🐶')
      expect(findByShortcode(emojiGroups(), 'dog')).toBeUndefined()
    })
  })

  describe('getEmojiGroups', () => {
    beforeEach(() => {
      vi.resetModules()
    })

    it('loads the Unicode data with the 9 groups and readable shortcodes', async () => {
      const { default: EmojiService } = await import('@/services/emoji/EmojiService')

      const groups = await EmojiService.getEmojiGroups()

      expect(groups.map((x) => x.id)).toEqual([
        'smileys_emotion',
        'people_body',
        'animals_nature',
        'food_drink',
        'travel_places',
        'activities',
        'objects',
        'symbols',
        'flags',
      ])
      expect(groups[0]!.emojis[0]).toEqual({
        emoji: '😀',
        name: 'grinning face',
        shortcode: 'grinning_face',
      })
    })

    it('loads the data only once', async () => {
      const { default: EmojiService } = await import('@/services/emoji/EmojiService')

      const first = await EmojiService.getEmojiGroups()
      const second = await EmojiService.getEmojiGroups()

      expect(second).toBe(first)
    })
  })
})
