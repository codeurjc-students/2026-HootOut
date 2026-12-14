using Autofac;
using HootOut.ChatServers.Repositories;
using HootOut.Contracts.ChatServers.Dtos;
using HootOut.Contracts.ChatServers.Requests;
using HootOut.Contracts.ChatServers.Services;
using HootOut.Contracts.Common;
using HootOut.Contracts.Common.Enums;
using HootOut.Contracts.Permissions.Dtos;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Contracts.Permissions.Requests;
using HootOut.Contracts.Permissions.Services;
using HootOut.Contracts.Users.Dtos;
using HootOut.Contracts.Users.Dtos.Request;
using HootOut.Contracts.Users.Services;

namespace HootOut.CommonIntegrationTests.Permissions
{
    /// <summary>
    /// Shared helpers to prepare permission scenarios through the real services:
    /// users, servers (with their default Admin and Member roles), members and custom roles.
    /// </summary>
    public sealed class ServerPermissionsTestHelper
    {
        /// <summary>Every real permission (without <see cref="ServerPermissionType.Undefined"/>).</summary>
        public static readonly ServerPermissionType[] AllPermissions = Enum.GetValues<ServerPermissionType>()
            .Where(x => x != ServerPermissionType.Undefined)
            .ToArray();

        /// <summary>Every real permission except <see cref="ServerPermissionType.SendMessages"/>, the one the Member role has by default.</summary>
        public static readonly ServerPermissionType[] ManagementPermissions = AllPermissions
            .Where(x => x != ServerPermissionType.SendMessages)
            .ToArray();

        public IPermissionsService PermissionsService { get; }
        public IChatServerService ChatServerService { get; }
        public IServerMemberRepository MemberRepository { get; }
        public IUserService UserService { get; }

        public ServerPermissionsTestHelper(IComponentContext container)
        {
            PermissionsService = container.Resolve<IPermissionsService>();
            ChatServerService = container.Resolve<IChatServerService>();
            MemberRepository = container.Resolve<IServerMemberRepository>();
            UserService = container.Resolve<IUserService>();
        }

        public async Task<UserDto> CreateUserAsync(string? username = null, CancellationToken ct = default)
        {
            var random = Guid.NewGuid().ToString();
            return await UserService.CreateUserAsync(new CreateUserRequest
            {
                Username = username ?? $"user-{random}",
                Email = $"{random}@hootout.com",
                Password = random
            }, ct);
        }

        /// <summary>Creates a server through the service, so the owner becomes a member with the Admin and Member roles.</summary>
        public Task<ChatServerDto> CreateServerAsync(Guid ownerId, string name = "server", CancellationToken ct = default)
            => ChatServerService.CreateChatServerAsync(new CreateChatServerRequest { Name = name }, ownerId, ct);

        /// <summary>The inviter invites the user and the user accepts. The new member gets the Member (default) role.</summary>
        public async Task<Guid> JoinServerAsync(Guid serverId, Guid inviterId, UserDto user, CancellationToken ct = default)
        {
            var invitation = await ChatServerService.InviteMemberAsync(
                new InviteServerMemberRequest { ChatServerId = serverId, Username = user.Username! }, inviterId, ct);

            var memberId = await ChatServerService.UpdateServerInvitationAsync(
                new UpdateServerInvitationRequest { Id = invitation.Id, Status = InvitationStatus.Accepted }, user.Id, ct);

            return memberId ?? throw new InvalidOperationException("The invitation could not be accepted");
        }

        public async Task<Guid> GetServerMemberIdAsync(Guid serverId, Guid userId, CancellationToken ct = default)
        {
            var member = await MemberRepository.GetServerMemberByUserIdAsync(serverId, userId, ct);
            return member?.Id ?? throw new InvalidOperationException($"User {userId} is not a member of the server {serverId}");
        }

        /// <summary>Creates a custom role with the given permissions. The admin must be able to create and modify roles.</summary>
        public async Task<ServerRoleDto> CreateRoleAsync(Guid serverId, Guid adminId, IEnumerable<ServerPermissionType> permissions, string? name = null, CancellationToken ct = default)
        {
            var role = await PermissionsService.CreateServerRoleAsync(
                new CreateRoleRequest { Name = name ?? $"role-{Guid.NewGuid():N}" }, serverId, adminId, ct);

            var permissionList = permissions.ToList();
            if (permissionList.Count > 0)
            {
                await PermissionsService.UpdateRolePermissionsAsync(
                    new UpdateRolePermissionsRequest { AddPermissions = permissionList }, serverId, role.Id, adminId, ct);
            }

            return role;
        }

        public async Task AssignRoleAsync(Guid serverId, Guid adminId, Guid roleId, Guid userId, CancellationToken ct = default)
        {
            var memberId = await GetServerMemberIdAsync(serverId, userId, ct);
            await PermissionsService.AddMemberToRoleAsync(new AddMemberToRoleRequest { ServerMemberId = memberId }, serverId, roleId, adminId, ct);
        }

        /// <summary>Creates a custom role with the permissions and assigns it to the user.</summary>
        public async Task<ServerRoleDto> GrantPermissionsAsync(Guid serverId, Guid adminId, Guid userId, CancellationToken ct, params ServerPermissionType[] permissions)
        {
            var role = await CreateRoleAsync(serverId, adminId, permissions, ct: ct);
            await AssignRoleAsync(serverId, adminId, role.Id, userId, ct);
            return role;
        }

        public async Task<ServerRoleDto> GetRoleByTypeAsync(Guid serverId, Guid adminId, ServerRoleType type, CancellationToken ct = default)
        {
            var roles = await PermissionsService.GetServerRolesAsync(new PageRequest { PageSize = 50 }, serverId, adminId, ct);
            return roles.Items.Single(x => x.Type == type);
        }

        /// <summary>Removes the user from the Member (default) role, so the user has no permission at all in the server.</summary>
        public async Task RemoveAllPermissionsAsync(Guid serverId, Guid adminId, Guid userId, CancellationToken ct = default)
        {
            var defaultRole = await GetRoleByTypeAsync(serverId, adminId, ServerRoleType.Default, ct);
            var memberId = await GetServerMemberIdAsync(serverId, userId, ct);
            await PermissionsService.RemoveMemberFromRoleAsync(serverId, defaultRole.Id, memberId, adminId, ct);
        }

        public async Task<IReadOnlyList<ServerPermissionType>> GetUserPermissionsAsync(Guid serverId, Guid userId, CancellationToken ct = default)
            => (await PermissionsService.GetUserPermissionsInServerByIdAsync(serverId, userId, ct)).ToList();
    }
}
