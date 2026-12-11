using HootOut.Contracts.ServerEmojis.Dtos;
using HootOut.Contracts.ServerEmojis.Requests;

namespace HootOut.Contracts.ServerEmojis.Services
{
    public interface IServerEmojiService
    {
        /// <summary>Every emoji of the server, oldest first, with signed URLs. Only for members of the server.</summary>
        Task<IEnumerable<ServerEmojiDto>> GetServerEmojisAsync(Guid serverId, Guid userId, CancellationToken ct);
        Task<ServerEmojiDto> CreateServerEmojiAsync(CreateServerEmojiRequest request, Guid serverId, Guid userId, CancellationToken ct);
        Task<ServerEmojiDto> UpdateServerEmojiAsync(UpdateServerEmojiRequest request, Guid serverId, Guid emojiId, Guid userId, CancellationToken ct);
        Task DeleteServerEmojiAsync(Guid serverId, Guid emojiId, Guid userId, CancellationToken ct);

        /// <summary>
        /// The emojis with these ids that belong to the server of the channel of the conversation and are not deleted,
        /// with signed URLs. Empty for a direct conversation. It does not check the user: the caller already did.
        /// </summary>
        Task<IReadOnlyList<CustomEmojiDto>> GetConversationEmojisAsync(Guid conversationId, IEnumerable<Guid> emojiIds, CancellationToken ct);
    }
}