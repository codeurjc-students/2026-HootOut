using HootOut.Contracts.MediaFile.Dtos;
using HootOut.Contracts.ServerStickers.Dtos;
using HootOut.ServerStickers.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace HootOut.ServerStickers.Mappers
{
    public static class ServerStickerToDto
    {
        public static ServerStickerDto ToDto(this ServerSticker sticker, MediaFileDto mediaFile)
        {
            return new ServerStickerDto
            {
                Id = sticker.Id,
                Name = sticker.Name,
                ChatServerId = sticker.ChatServerId,
                CreatorId = sticker.CreatorId,
                MediaFileId = sticker.MediaFileId,
                FileName = mediaFile.FileName,
                ContentType = mediaFile.ContentType,
                CreatedAt = sticker.CreatedAt,
                ModifiedAt = sticker.ModifiedAt,
            };
        }
    }
}
