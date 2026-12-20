using HootOut.Contracts.ChatServers.Dtos;
using HootOut.Contracts.ChatServers.Requests;
using HootOut.Contracts.Common;

namespace HootOut.Contracts.ChatServers.Services
{
    public interface IChatServerService
    {
        Task<ChatServerDto> CreateChatServerAsync(CreateChatServerRequest request, Guid ownerId, CancellationToken ct = default);
        Task<ChatServerDto> UpdateChatServerAsync(Guid serverId, UpdateChatServerRequest request, Guid userId, CancellationToken ct = default);
        Task<PageResult<ChatServerDto>> GetServerDtosByUserIdAsync(PageRequest request, Guid userId, CancellationToken ct = default);
        Task<ChatServerDto?> GetServerDtoByIdAsync(Guid serverId, Guid userId, CancellationToken ct = default);
        Task<PageResult<ServerInvitationDto>> GetUserServerInvitations(Guid userId, PageRequest request, CancellationToken ct = default);
        Task<PageResult<ServerInvitationDto>> GetServerInvitationsAsync(Guid serverId, Guid userId, PageRequest request, CancellationToken ct = default);
        Task<ServerInvitationDto> InviteMemberAsync(InviteServerMemberRequest request, Guid serverId, Guid invitedBy, CancellationToken ct = default);
        Task<Guid?> UpdateServerInvitationAsync(UpdateServerInvitationRequest request, Guid invitationId, Guid userId, CancellationToken ct = default);
        Task<PageResult<ServerMemberDto>> GetServerMemberDtosAsync(Guid serverId, Guid userId, PageRequest request, CancellationToken ct = default);
        Task ValidateUserCanReceiveMessageAsync(Guid conversationId, Guid userId, CancellationToken ct);
        Task ValidateUserCanSendMessageAsync(Guid conversationId, Guid userId, CancellationToken ct);
        /// <summary>Throws a ValidationException if the user is not an active member of the server.</summary>
        Task ValidateUserIsServerMemberAsync(Guid serverId, Guid userId, CancellationToken ct = default);
        Task<IEnumerable<Guid>> GetServerMemberIdsAsync(Guid serverId, Guid userId, CancellationToken ct = default);
        Task<IEnumerable<Guid>> GetServerIdsByUserIdAsync(Guid userId, CancellationToken ct = default);
        /// <summary>
        /// Removes the member <paramref name="serverMemberId"/> from the server (soft delete) together with its roles.
        /// The user needs <c>KickMembers</c>, cannot kick itself or the owner, and cannot kick a member with more
        /// permissions (only Admins can kick Admins).
        /// </summary>
        /// <exception cref="FluentValidation.ValidationException">The user or the member are not part of the server, the user kicks itself or the owner.</exception>
        /// <exception cref="HootOut.Contracts.Common.Exceptions.ForbiddenException">The user lacks the permission or the member is above the user.</exception>
        Task KickServerMemberAsync(Guid serverId, Guid serverMemberId, Guid userId, CancellationToken ct = default);
    }
}
