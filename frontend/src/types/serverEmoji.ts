export interface ServerEmoji {
  id: string
  name: string
  chatServerId: string
  creatorId: string
  mediaFileId: string
  fileName: string
  contentType: string
  url: string
  createdAt?: string | undefined
  modifiedAt?: string | undefined
}

export interface CreateServerEmojiRequest {
  name: string
  mediaFileId: string
}

export interface UpdateServerEmojiRequest {
  name: string
}
