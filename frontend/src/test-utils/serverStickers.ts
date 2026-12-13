import type { ServerSticker } from '@/types'

export function serverSticker(id: string, name = id, serverId = 's1'): ServerSticker {
  return {
    id,
    name,
    chatServerId: serverId,
    creatorId: 'u1',
    mediaFileId: `file-${id}`,
    fileName: `${name}.png`,
    contentType: 'image/png',
    url: `https://media.test/${id}.png`,
    createdAt: '2026-12-10T10:00:00Z',
  }
}
