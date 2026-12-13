using HootOut.Contracts.MediaFile.Dtos;
using HootOut.Contracts.ServerStickers.Dtos;
using HootOut.ServerStickers.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace HootOut.ServerStickers.Repositories
{
    public interface IServerStickerRepository
    {
        /// <summary>The stickers of the server that are not deleted, oldest first. Url is left empty.</summary>
        Task<IEnumerable<ServerStickerDto>> GetServerStickersAsync(Guid serverId, CancellationToken ct);
        /// <summary>The sticker if it belongs to the server and is not deleted. Url is left empty.</summary>
        Task<ServerStickerDto?> GetServerStickerDtoByIdAsync(Guid serverId, Guid stickerId, CancellationToken ct);
        Task<ServerSticker?> GetServerStickerByIdAsync(Guid serverId, Guid stickerId, CancellationToken ct);
        Task<int> CountServerStickersAsync(Guid serverId, CancellationToken ct);
        /// <summary>The media file if it exists and is not deleted.</summary>
        Task<MediaFileDto?> GetMediaFileAsync(Guid mediaFileId, CancellationToken ct);
    }
}
