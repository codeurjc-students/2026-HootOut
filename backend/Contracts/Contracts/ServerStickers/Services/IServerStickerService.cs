using HootOut.Contracts.ServerStickers.Dtos;
using HootOut.Contracts.ServerStickers.Requests;

namespace HootOut.Contracts.ServerStickers.Services
{
    public interface IServerStickerService
    {
        /// <summary>Every sticker of the server, oldest first, with signed URLs. Only for members of the server.</summary>
        Task<IEnumerable<ServerStickerDto>> GetServerStickersAsync(Guid serverId, Guid userId, CancellationToken ct);
        Task<ServerStickerDto> CreateServerStickerAsync(CreateServerStickerRequest request, Guid serverId, Guid userId, CancellationToken ct);
        Task<ServerStickerDto> UpdateServerStickerAsync(UpdateServerStickerRequest request, Guid serverId, Guid stickerId, Guid userId, CancellationToken ct);
        Task DeleteServerStickerAsync(Guid serverId, Guid stickerId, Guid userId, CancellationToken ct);

        /// <summary>
        /// The stickers with these ids that belong to the server of the channel of the conversation and are not deleted,
        /// with signed URLs. Empty for a direct conversation. It does not check the user: the caller already did.
        /// </summary>
        Task<IReadOnlyList<MessageStickerDto>> GetConversationStickersAsync(Guid conversationId, IEnumerable<Guid> stickerIds, CancellationToken ct);

        /// <summary>
        /// The sticker of each of these messages of the conversation, by the id of the message, with signed URLs.
        /// A message whose sticker was deleted is left out.
        /// </summary>
        Task<IReadOnlyDictionary<Guid, MessageStickerDto>> GetMessagesStickersAsync(Guid conversationId, IEnumerable<Guid> messageIds, CancellationToken ct);
    }
}
