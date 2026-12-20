using FluentValidation;
using FluentValidation.Results;
using HootOut.ChatServers.Entities;
using HootOut.ChatServers.Mappers;
using HootOut.ChatServers.Repositories;
using HootOut.CommonDomain.FileStorage;
using HootOut.CommonDomain.Persistence;
using HootOut.Contracts.ChatServers.Dtos;
using HootOut.Contracts.ChatServers.Requests;
using HootOut.Contracts.ChatServers.Services;
using HootOut.Contracts.Common;
using HootOut.Contracts.Common.Enums;
using HootOut.Contracts.Common.Saver;
using HootOut.Contracts.MediaFile;
using HootOut.Contracts.MediaFile.Services;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Contracts.Permissions.Services;
using HootOut.Contracts.Users.Dtos;
using HootOut.Contracts.Users.Services;

namespace HootOut.ChatServers.Services
{
    public sealed class ChatServerService : IChatServerService
    {
        private readonly ISaver<ChatServer> serverSaver;
        private readonly ISaver<ServerMember> memberSaver;
        private readonly ISaver<ServerInvitation> serverInvitationSaver;
        private readonly IChatServerRepository serverRepository;
        private readonly IServerMemberRepository memberRepository;
        private readonly IServerInvitationRepository invitationRepository;
        private readonly IUserService userService;
        private readonly IMediaUrlService mediaUrlService;
        private readonly IPersistenceProvider provider;
        private readonly IPermissionsService permissionsService;
        private readonly IMediaFileService mediaFileService;

        public ChatServerService(
            ISaver<ChatServer> serverSaver,
            ISaver<ServerMember> memberSaver,
            ISaver<ServerInvitation> serverInvitationSaver,
            IChatServerRepository serverRepository,
            IUserService userService,
            IServerInvitationRepository invitationRepository,
            IServerMemberRepository memberRepository,
            IMediaUrlService mediaUrlService,
            IPersistenceProvider provider,
            IPermissionsService permissionsService,
            IMediaFileService mediaFileService
            )
        {
            this.serverSaver = serverSaver ?? throw new ArgumentNullException(nameof(serverSaver));
            this.serverRepository = serverRepository ?? throw new ArgumentNullException(nameof(serverRepository));
            this.memberSaver = memberSaver ?? throw new ArgumentNullException(nameof(memberSaver));
            this.serverInvitationSaver = serverInvitationSaver ?? throw new ArgumentNullException(nameof(serverInvitationSaver));
            this.userService = userService ?? throw new ArgumentNullException(nameof(userService));
            this.invitationRepository = invitationRepository ?? throw new ArgumentNullException(nameof(invitationRepository));
            this.memberRepository = memberRepository ?? throw new ArgumentNullException(nameof(memberRepository));
            this.mediaUrlService = mediaUrlService ?? throw new ArgumentException(nameof(mediaUrlService));
            this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
            this.permissionsService = permissionsService ?? throw new ArgumentNullException(nameof(permissionsService));
            this.mediaFileService = mediaFileService ?? throw new ArgumentNullException(nameof(mediaFileService));
        }

        public async Task<ChatServerDto> CreateChatServerAsync(CreateChatServerRequest request, Guid ownerId, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            request.Validate();

            await using var conn = await provider.OpenConnectionAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);

            var newServer = Persistable.CreateNew<ChatServer>();

            newServer.Name = request.Name;
            newServer.Description = request.Description;
            newServer.ProfilePictureId = request.ProfilePictureId;
            newServer.OwnerId = ownerId;

            await serverSaver.SaveAsync(newServer, tx, ct);

            var member = Persistable.CreateNew<ServerMember>();
            member.ChatServerId = newServer.Id;
            member.UserId = ownerId;

            await memberSaver.SaveAsync(member, tx, ct);

            await permissionsService.CreateDefaultServerRoles(newServer.Id, member.Id, tx, ct);

            await tx.CommitAsync(ct);

            var server = newServer.ToDto();

            if (server.ProfilePicture != null)
            {
                server.ProfilePicture.Url = await mediaUrlService.GetViewUrlAsync(server.ProfilePicture.MediaFileId, server.ProfilePicture.ContentType, server.ProfilePicture.FileName) ?? "";
            }

            return server;
        }

        public async Task<ChatServerDto> UpdateChatServerAsync(Guid serverId, UpdateChatServerRequest request, Guid userId, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            await ValidateUserIsInServer(serverId, userId, ct);
            // The permission goes before the request: without it the user learns nothing about the picture
            await permissionsService.ValidateUserHasPermissionAsync(serverId, userId, ServerPermissionType.ModifyServer, ct);

            request = request with { Name = request.Name?.Trim() ?? string.Empty };
            request.Validate();

            if (request.ProfilePictureId.HasValue)
            {
                var mediaFile = await mediaFileService.GetMediaFileByIdAsync(request.ProfilePictureId.Value, ct);
                if (mediaFile == null || mediaFile.OwnerId != userId || !ProfilePictureRules.AllowedContentTypes.Contains(mediaFile.ContentType))
                {
                    throw new ValidationException(new[] { new ValidationFailure("ProfilePictureId", "Invalid profile picture file") });
                }
            }

            await serverRepository.UpdateServerProfileAsync(serverId, request.Name, request.ProfilePictureId, ct);

            return await GetServerDtoByIdAsync(serverId, userId, ct)
                ?? throw new ValidationException(new[] { new ValidationFailure("Server", "The server could not be found") });
        }

        public async Task<PageResult<ChatServerDto>> GetServerDtosByUserIdAsync(PageRequest request, Guid userId, CancellationToken ct = default)
        {
            var servers = await serverRepository.GetServerDtosByUserIdAsync(request, userId, ct);
            foreach (var server in servers.Items)
            {
                if (server.ProfilePicture != null)
                {
                    server.ProfilePicture.Url = await mediaUrlService.GetViewUrlAsync(server.ProfilePicture.MediaFileId, server.ProfilePicture.ContentType, server.ProfilePicture.FileName) ?? "";
                }
            }
            return servers;
        }

        public async Task<ChatServerDto?> GetServerDtoByIdAsync(Guid serverId, Guid userId, CancellationToken ct = default)
        {
            await ValidateUserIsInServer(serverId, userId, ct);
            var server = await serverRepository.GetServerDtoByIdAsync(serverId, ct);
            if (server != null && server.ProfilePicture != null)
            {
                server.ProfilePicture.Url = await mediaUrlService.GetViewUrlAsync(server.ProfilePicture.MediaFileId, server.ProfilePicture.ContentType, server.ProfilePicture.FileName) ?? "";
            }
            return server;
        }

        public async Task<PageResult<ServerMemberDto>> GetServerMemberDtosAsync(Guid serverId, Guid userId, PageRequest request, CancellationToken ct = default)
        {
            await ValidateUserIsInServer(serverId, userId, ct);

            var members = await memberRepository.GetServerMemberDtosAsync(serverId, request, ct);

            foreach (var member in members.Items)
            {
                if (member.ProfilePicture != null)
                {
                    member.ProfilePicture.Url = await mediaUrlService.GetViewUrlAsync(member.ProfilePicture.MediaFileId, member.ProfilePicture.ContentType, member.ProfilePicture.FileName) ?? "";
                }
            }

            return members;
        }

        public async Task<PageResult<ServerInvitationDto>> GetServerInvitationsAsync(Guid serverId, Guid userId, PageRequest request, CancellationToken ct = default)
        {
            await ValidateUserIsInServer(serverId, userId, ct);

            return await invitationRepository.GetServerInvitationDtosAsync(serverId, request, ct);
        }

        public async Task<ServerInvitationDto> InviteMemberAsync(InviteServerMemberRequest request, Guid serverId, Guid userId, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (Guid.Empty == serverId)
            {
                throw new ValidationException(new[] { new ValidationFailure("Server", "The server is required") });
            }
            request.Validate();

            await ValidateUserIsInServer(serverId, userId, ct);
            await permissionsService.ValidateUserHasPermissionAsync(serverId, userId, ServerPermissionType.AddMembers, ct);

            UserDto? invitedUser = await userService.GetUserDtoByUsernameAsync(request.Username, ct);

            if (invitedUser == null)
            {
                throw new ValidationException(new[] { new ValidationFailure("Username", "Cannot find a user with this username") });
            }

            await ValidateUserIsAlreadyAMember(serverId, invitedUser.Id, ct);

            var pending = await invitationRepository.GetPendingServerInvitationAsync(serverId, invitedUser.Id, ct);
            if (pending != null)
            {
                throw new ValidationException(new[] { new ValidationFailure("Username", "This user already has a pending invitation to the server") });
            }

            var serverInvitation = Persistable.CreateNew<ServerInvitation>();
            serverInvitation.ChatServerId = serverId;
            serverInvitation.UserId = invitedUser.Id;
            serverInvitation.InvitedBy = userId;
            serverInvitation.Status = InvitationStatus.Pending;

            await serverInvitationSaver.SaveAsync(serverInvitation, ct);
            return serverInvitation.ToDto();
        }

        public async Task<Guid?> UpdateServerInvitationAsync(UpdateServerInvitationRequest request, Guid invitationId, Guid userId, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (Guid.Empty == invitationId)
            {
                throw new ValidationException(new[] { new ValidationFailure("Invitation", "The invitation is required") });
            }
            request.Validate();

            switch (request.Status)
            {
                case InvitationStatus.Accepted:
                    return await AcceptInvitationAsync(invitationId, userId, ct);

                case InvitationStatus.Rejected:
                    return await RejectServerInvitation(invitationId, userId, ct);

                case InvitationStatus.Revoked:
                    return await RevokeServerInvitation(invitationId, userId, ct);
                default:
                    throw new ValidationException(new[] { new ValidationFailure("Status", "Invalid invitation status") });
            }
        }
        public Task<IEnumerable<Guid>> GetServerIdsByUserIdAsync(Guid userId, CancellationToken ct = default)
        {
            return memberRepository.GetServerIdsByUserIdAsync(userId, ct);
        }

        /// <summary>Members of the server. Throws ValidationException if <paramref name="userId"/> is not a member.</summary>
        public async Task<IEnumerable<Guid>> GetServerMemberIdsAsync(Guid serverId, Guid userId, CancellationToken ct = default)
        {
            ServerMember? member = await memberRepository.GetServerMemberByUserIdAsync(serverId, userId, ct);
            if (member == null)
                throw new ValidationException(new[] { new ValidationFailure("member", "User is not a member of the server") });

            return await memberRepository.GetServerMemberIdsAsync(serverId, ct);
        }

        public async Task KickServerMemberAsync(Guid serverId, Guid serverMemberId, Guid userId, CancellationToken ct = default)
        {
            await ValidateUserIsInServer(serverId, userId, ct);
            await permissionsService.ValidateUserHasPermissionAsync(serverId, userId, ServerPermissionType.KickMembers, ct);

            // Only an active member of THIS server: the id of a member of another server is "not found" here
            ServerMember? member = await memberRepository.GetServerMemberByIdAsync(serverId, serverMemberId, ct);
            if (member == null)
            {
                throw new ValidationException(new[] { new ValidationFailure("Member", "The member is not part of this server") });
            }

            if (member.UserId == userId)
            {
                throw new ValidationException(new[] { new ValidationFailure("Member", "You cannot kick yourself from the server") });
            }

            await permissionsService.ValidateUserCanKickMemberAsync(serverId, userId, member.Id, member.UserId, ct);

            await using var conn = await provider.OpenConnectionAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);

            await memberSaver.DeleteAsync(member, tx, ct);
            await permissionsService.RemoveMemberFromAllRolesAsync(member.Id, tx, ct);

            await tx.CommitAsync(ct);
        }

        public async Task<PageResult<ServerInvitationDto>> GetUserServerInvitations(Guid userId, PageRequest request, CancellationToken ct = default)
        {
            return await invitationRepository.GetUserServerInvitationDtosAsync(userId, request, ct);
        }

        public async Task ValidateUserCanReceiveMessageAsync(Guid conversationId, Guid userId, CancellationToken ct)
        {
            var serverId = await serverRepository.GetServerIdByConversationAndUserIdAsync(conversationId, userId, ct);
            if (serverId == null)
            {
                throw new ValidationException(new[] { new ValidationFailure("Message", $"The conversation could not be found {conversationId} {userId}", new { conversationId, userId }) });
            }
        }

        public async Task ValidateUserCanSendMessageAsync(Guid conversationId, Guid userId, CancellationToken ct)
        {
            var serverId = await serverRepository.GetServerIdByConversationAndUserIdAsync(conversationId, userId, ct);
            if (serverId == null)
            {
                throw new ValidationException(new[] { new ValidationFailure("Message", $"The conversation could not be found {conversationId} {userId}", new { conversationId, userId }) });
            }

            await permissionsService.ValidateUserHasPermissionAsync(serverId.Value, userId, ServerPermissionType.SendMessages, ct);
        }

        private async Task<Guid?> AcceptInvitationAsync(Guid invitationId, Guid userId, CancellationToken ct)
        {
            var invitation = await ValidateServerInvitation(invitationId, userId, ct);

            await using var conn = await provider.OpenConnectionAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);

            var memberId = await invitationRepository.AcceptServerInvitationAsync(invitation, tx, ct);
            // Assign default role 

            if (memberId.HasValue)
            {
                await permissionsService.AddMemberToDefaultRole(invitation.ChatServerId, memberId.Value, tx, ct);
            }

            await tx.CommitAsync(ct);


            return memberId;
        }

        private async Task<Guid?> RejectServerInvitation(Guid invitationId, Guid userId, CancellationToken ct)
        {
            var invitation = await ValidateServerInvitation(invitationId, userId, ct);

            invitation.Status = InvitationStatus.Rejected;
            await serverInvitationSaver.SaveAsync(invitation, ct);

            return null;
        }
        private async Task<Guid?> RevokeServerInvitation(Guid invitationId, Guid userId, CancellationToken ct)
        {
            ServerInvitation? invitation = await invitationRepository.GetServerInvitationByIdAsync(invitationId, ct);

            if (invitation == null || invitation.Status != InvitationStatus.Pending)
            {
                throw new ValidationException(new[] { new ValidationFailure("Invitation", "Invalid invitation") });
            }

            ServerMember? member = await memberRepository.GetServerMemberByUserIdAsync(invitation.ChatServerId, userId, ct);
            if (member == null)
                throw new ValidationException(new[] { new ValidationFailure("Member", "User is not a member of the server") });

            invitation.Status = InvitationStatus.Revoked;
            await serverInvitationSaver.SaveAsync(invitation, ct);

            return null;
        }

        private async Task<ServerInvitation> ValidateServerInvitation(Guid invitationId, Guid userId, CancellationToken ct)
        {
            ServerInvitation? invitation = await invitationRepository.GetServerInvitationByIdAsync(invitationId, ct);

            if (invitation == null || invitation.UserId != userId || invitation.Status != InvitationStatus.Pending)
            {
                throw new ValidationException(new[] { new ValidationFailure("Invitation", "Invalid invitation") });
            }

            await ValidateUserIsAlreadyAMember(invitation.ChatServerId, userId, ct);


            return invitation;
        }

        public Task ValidateUserIsServerMemberAsync(Guid serverId, Guid userId, CancellationToken ct = default)
            => ValidateUserIsInServer(serverId, userId, ct);

        private async Task ValidateUserIsInServer(Guid serverId, Guid userId, CancellationToken ct)
        {
            ServerMember? member = await memberRepository.GetServerMemberByUserIdAsync(serverId, userId, ct);
            if (member == null)
            {
                throw new ValidationException(new[] { new ValidationFailure("Validation", "The user is not a member of the server") });
            }
            return;
        }

        private async Task ValidateUserIsAlreadyAMember(Guid serverId, Guid userId, CancellationToken ct)
        {
            ServerMember? member = await memberRepository.GetServerMemberByUserIdAsync(serverId, userId, ct);
            if (member != null)
                throw new ValidationException(new[] { new ValidationFailure("Member", "User is already a member") });
        }
    }
}