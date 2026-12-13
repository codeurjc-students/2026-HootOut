export interface EmojiItem {
  /** The emoji itself, as Unicode text. For a custom emoji, ":name:", which is what gets written */
  emoji: string
  /** Readable name, shown as the button title: "grinning face" */
  name: string
  /** Written between colons to find or type it: grinning_face */
  shortcode: string
  /** Only for the custom emojis of a server */
  custom?: { id: string; url: string }
}

export interface EmojiGroup {
  id: string
  name: string
  /** Emoji shown on the group's tab */
  icon: string
  emojis: EmojiItem[]
}
