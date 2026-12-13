using HootOut.Contracts.ServerStickers.Dtos;
using HootOut.Contracts.ServerStickers.Requests;
using System;
using System.Collections.Generic;
using System.Text;

namespace HootOut.Contracts.ServerStickers.Services
{
    public interface IServerStickerService
    {
        /// <summary>Every sticker of the server, oldest first, with signed URLs. Only for members of the server.</summary>
        Task<IEnumerable<ServerStickerDto>> GetServerStickersAsync(Guid serverId, Guid userId, CancellationToken ct);
        Task<ServerStickerDto> CreateServerStickerAsync(CreateServerStickerRequest request, Guid serverId, Guid userId, CancellationToken ct);
        Task<ServerStickerDto> UpdateServerStickerAsync(UpdateServerStickerRequest request, Guid serverId, Guid stickerId, Guid userId, CancellationToken ct);
        Task DeleteServerStickerAsync(Guid serverId, Guid stickerId, Guid userId, CancellationToken ct);
    }
}
