import type { UserInfo } from './userInfo'

/** What a message is. The values are the ones of the server */
export enum ChatMessageType {
  Text = 10,
  Sticker = 20,
}

export interface ChatMessage {
  id: string
  author: UserInfo
  content: string
  chatConversationId: string
  attachments: MessageAttachment[]
  /** Custom emojis of the content that still exist. A token without its emoji here is shown as text */
  customEmojis?: CustomEmoji[]
  /** Text when it is not set. A message of type Sticker has no text nor attachments */
  type?: ChatMessageType
  /** The sticker of a message of type Sticker, with its URL. Null when the sticker was deleted */
  sticker?: MessageSticker | null
  createdAt: string | null
  modifiedAt: string | null
}

/** A custom emoji used in a message */
export interface CustomEmoji {
  id: string
  name: string
  url: string
}

/** The sticker of a message */
export interface MessageSticker {
  id: string
  name: string
  url: string
}

export interface MessageAttachment {
  id?: string
  messageId?: string
  mediaFileId: string
  contentType?: string
  fileName?: string
  url?: string
  downloadUrl?: string
}

export interface CreateChatMessage {
  content: string
}

/** What is sent to send a sticker: only the sticker */
export interface CreateStickerMessage {
  type: ChatMessageType.Sticker
  stickerId: string
  content: ''
  attachments: []
}
