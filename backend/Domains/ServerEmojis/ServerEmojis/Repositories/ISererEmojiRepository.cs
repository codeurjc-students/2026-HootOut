using HootOut.Contracts.MediaFile.Dtos;
using HootOut.Contracts.ServerEmojis.Dtos;
using HootOut.ServerEmojis.Entities;

namespace HootOut.ServerEmojis.Repositories
{
    public interface IServerEmojiRepository
    {
        /// <summary>The emojis of the server that are not deleted, oldest first. Url is left empty.</summary>
        Task<IEnumerable<ServerEmojiDto>> GetServerEmojisAsync(Guid serverId, CancellationToken ct);
        /// <summary>The emoji if it belongs to the server and is not deleted. Url is left empty.</summary>
        Task<ServerEmojiDto?> GetServerEmojiDtoByIdAsync(Guid serverId, Guid emojiId, CancellationToken ct);
        Task<ServerEmoji?> GetServerEmojiByIdAsync(Guid serverId, Guid emojiId, CancellationToken ct);
        /// <summary>True if another emoji of the server, not deleted, has the name (case insensitive).</summary>
        Task<bool> ExistsServerEmojiWithNameAsync(Guid serverId, string name, Guid? excludeEmojiId, CancellationToken ct);
        Task<int> CountServerEmojisAsync(Guid serverId, CancellationToken ct);
        /// <summary>The media file if it exists and is not deleted.</summary>
        Task<MediaFileDto?> GetMediaFileAsync(Guid mediaFileId, CancellationToken ct);
        /// <summary>The emojis with these ids of the server whose channel has this conversation, not deleted. Url is left empty.</summary>
        Task<IEnumerable<ServerEmojiDto>> GetConversationEmojisAsync(Guid conversationId, IReadOnlyCollection<Guid> emojiIds, CancellationToken ct);
    }
}
