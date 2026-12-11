import type { UserInfo } from './userInfo'

export interface ChatMessage {
  id: string
  author: UserInfo
  content: string
  chatConversationId: string
  attachments: MessageAttachment[]
  /** Custom emojis of the content that still exist. A token without its emoji here is shown as text */
  customEmojis?: CustomEmoji[]
  createdAt: string | null
  modifiedAt: string | null
}

/** A custom emoji used in a message */
export interface CustomEmoji {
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
