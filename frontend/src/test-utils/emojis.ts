import type { EmojiGroup } from '@/types'

// A small set of emoji groups, so tests do not load the whole Unicode data
export function emojiGroups(): EmojiGroup[] {
  return [
    {
      id: 'smileys_emotion',
      name: 'Smileys & Emotion',
      icon: '😀',
      emojis: [
        { emoji: '😀', name: 'grinning face', shortcode: 'grinning_face' },
        {
          emoji: '😄',
          name: 'grinning face with smiling eyes',
          shortcode: 'grinning_face_with_smiling_eyes',
        },
        { emoji: '😂', name: 'face with tears of joy', shortcode: 'face_with_tears_of_joy' },
        { emoji: '🙂', name: 'slightly smiling face', shortcode: 'slightly_smiling_face' },
      ],
    },
    {
      id: 'people_body',
      name: 'People & Body',
      icon: '👋',
      emojis: [
        { emoji: '👋', name: 'waving hand', shortcode: 'waving_hand' },
        { emoji: '👍', name: 'thumbs up', shortcode: 'thumbs_up' },
        { emoji: '👨‍👩‍👧', name: 'family: man, woman, girl', shortcode: 'family_man_woman_girl' },
      ],
    },
    {
      id: 'animals_nature',
      name: 'Animals & Nature',
      icon: '🐶',
      emojis: [{ emoji: '🐶', name: 'dog face', shortcode: 'dog_face' }],
    },
  ]
}
