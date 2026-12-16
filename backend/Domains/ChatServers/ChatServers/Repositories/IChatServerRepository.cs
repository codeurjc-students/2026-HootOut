using HootOut.ChatServers.Entities;
using HootOut.Contracts.ChatServers.Dtos;
using HootOut.Contracts.Common;

namespace HootOut.ChatServers.Repositories
{
    public interface IChatServerRepository
    {
        Task<PageResult<ChatServerDto>> GetServerDtosByUserIdAsync(PageRequest request, Guid userId, CancellationToken ct = default);
        Task<ChatServerDto?> GetServerDtoByIdAsync(Guid serverId, CancellationToken ct);
        Task UpdateServerProfileAsync(Guid serverId, string name, Guid? profilePictureId, CancellationToken ct);
        Task<Guid?> GetServerIdByConversationAndUserIdAsync(Guid conversationId, Guid userId, CancellationToken ct);
    }
}
