export interface ServerSticker {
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

export interface CreateServerStickerRequest {
  name: string
  mediaFileId: string
}

export interface UpdateServerStickerRequest {
  name: string
}
