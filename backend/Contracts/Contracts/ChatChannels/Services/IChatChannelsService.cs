using HootOut.Contracts.ChatChannels.Dtos;
using HootOut.Contracts.ChatChannels.Requests;

namespace HootOut.Contracts.ChatChannels.Services
{
    public interface IChatChannelsService
    {
        Task<ChatChannelDto> CreateChatChannelAsync(CreateChatChannelRequest request, Guid serverId, Guid userId, CancellationToken ct = default);
        Task<ChatChannelDto> UpdateChatChannelAsync(UpdateChatChannelRequest request, Guid channelId, Guid userId, CancellationToken ct = default);
        Task<Guid> DeleteChatChannelAsync(Guid channelId, Guid userId, CancellationToken ct = default);
        /// <summary>Channels of the server. Throws a ValidationException if the user is not a member of the server.</summary>
        Task<IEnumerable<ChatChannelDto>> GetChannelsByServerIdAsync(Guid serverId, Guid userId, CancellationToken ct = default);
    }
}
