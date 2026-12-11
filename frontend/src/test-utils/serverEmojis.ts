import type { ServerEmoji } from '@/types'

export function serverEmoji(id: string, name = id, serverId = 's1'): ServerEmoji {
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
