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
    }
}