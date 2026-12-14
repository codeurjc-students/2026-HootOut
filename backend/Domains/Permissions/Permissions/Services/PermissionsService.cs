using FluentValidation;
using FluentValidation.Results;
using HootOut.CommonDomain.FileStorage;
using HootOut.Contracts.ChatServers.Dtos;
using HootOut.Contracts.Common;
using HootOut.Contracts.Common.Exceptions;
using HootOut.Contracts.Common.Saver;
using HootOut.Contracts.Permissions.Dtos;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Contracts.Permissions.Requests;
using HootOut.Contracts.Permissions.Services;
using HootOut.Permissions.Entities;
using HootOut.Permissions.Mappers;
using HootOut.Permissions.Repositories;
using System.Data;
using System.Data.Common;

namespace HootOut.Permissions.Services
{
    public class PermissionsService : IPermissionsService
    {
        private readonly ISaver<ServerRole> serverRoleSaver;
        private readonly ISaver<MemberRole> memberRoleSaver;
        private readonly ISaver<RolePermission> permissionsSaver;
        private readonly IPermissionsRepository permissionsRepository;
        private readonly IMediaUrlService mediaUrlService;

        /// <summary>Every real permission. Undefined (0) is not a permission and cannot be stored in the database.</summary>
        private static readonly ServerPermissionType[] AllPermissions = Enum.GetValues<ServerPermissionType>()
            .Where(x => x != ServerPermissionType.Undefined)
            .ToArray();

        public PermissionsService(
            ISaver<ServerRole> serverRoleSaver,
            ISaver<MemberRole> memberRoleSaver,
            ISaver<RolePermission> permissionsSaver,
            IPermissionsRepository permissionsRepository,
            IMediaUrlService mediaUrlService)
        {
            this.serverRoleSaver = serverRoleSaver ?? throw new ArgumentNullException(nameof(serverRoleSaver));
            this.memberRoleSaver = memberRoleSaver ?? throw new ArgumentNullException(nameof(memberRoleSaver));
            this.permissionsSaver = permissionsSaver ?? throw new ArgumentNullException(nameof(permissionsSaver));
            this.permissionsRepository = permissionsRepository ?? throw new ArgumentNullException(nameof(permissionsRepository));
            this.mediaUrlService = mediaUrlService ?? throw new ArgumentNullException(nameof(mediaUrlService));
        }

        public async Task<IEnumerable<ServerPermissionType>> GetUserPermissionsInServerByIdAsync(Guid serverId, Guid userId, CancellationToken ct)
        {
            var isAdmin = await permissionsRepository.IsUserAServerAdmin(serverId, userId, ct);
            if (isAdmin)
            {
                return AllPermissions;
            }

            return await permissionsRepository.GetUserPermissionsInServerAsync(serverId, userId, ct);
        }
        public async Task<PageResult<ServerRoleDto>> GetServerRolesAsync(PageRequest request, Guid serverId, Guid userId, CancellationToken ct)
        {
            await ValidateUserHasPermissionAsync(serverId, userId, ServerPermissionType.ModifyRoles, ct);

            return await permissionsRepository.GetServerRolesAsync(request, serverId, ct);
        }
        public async Task<ServerRoleDto?> GetServerRoleAsync(Guid serverId, Guid roleId, Guid userId, CancellationToken ct)
        {
            await ValidateUserHasPermissionAsync(serverId, userId, ServerPermissionType.ModifyRoles, ct);

            return (await permissionsRepository.GetServerRoleByIdAsync(serverId, roleId, ct))?.ToDto();
        }
        public async Task<ServerRoleDto> CreateServerRoleAsync(CreateRoleRequest request, Guid serverId, Guid userId, CancellationToken ct)
        {
            ArgumentNullException.ThrowIfNull(request);
            request.Validate();

            await ValidateUserHasPermissionAsync(serverId, userId, ServerPermissionType.CreateRoles, ct);

            var existingRole = await permissionsRepository.GetServerRoleByServerIdAndName(serverId, request.Name, ct);

            if (existingRole != null)
            {
                throw new ValidationException(new[] { new ValidationFailure("Name", "There is a role with that name already") });
            }

            var newRole = Persistable.CreateNew<ServerRole>();
            newRole.ChatServerId = serverId;
            newRole.Name = request.Name;
            newRole.Type = ServerRoleType.Custom;

            await serverRoleSaver.SaveAsync(newRole, ct);

            return newRole.ToDto();
        }
        public async Task<ServerRoleDto> UpdateServerRoleAsync(UpdateRoleRequest request, Guid serverId, Guid roleId, Guid userId, CancellationToken ct)
        {
            ArgumentNullException.ThrowIfNull(request);
            request.Validate();

            ServerRole? role = await permissionsRepository.GetServerRoleByIdAsync(serverId, roleId, ct);
            if (role == null)
            {
                throw new ValidationException(new[] { new ValidationFailure("Role", "The role cannot be found") });
            }

            if (role.Type != ServerRoleType.Custom)
            {
                throw new ValidationException(new[] { new ValidationFailure("Type", "This role cannot be modified") });
            }

            await ValidateUserHasPermissionAsync(serverId, userId, ServerPermissionType.ModifyRoles, ct);

            var existingRole = await permissionsRepository.GetServerRoleByServerIdAndName(serverId, request.Name, ct);
            if (existingRole != null && existingRole.Id != role.Id)
            {
                throw new ValidationException(new[] { new ValidationFailure("Name", "There is a role with that name already") });
            }

            role.Name = request.Name;
            role.ModifiedAt = DateTime.UtcNow;

            await serverRoleSaver.SaveAsync(role, ct);

            return role.ToDto();
        }

        public async Task DeleteServerRoleAsync(Guid serverId, Guid roleId, Guid userId, CancellationToken ct)
        {
            ServerRole? role = await permissionsRepository.GetServerRoleByIdAsync(serverId, roleId, ct);
            if (role == null)
            {
                throw new ValidationException(new[] { new ValidationFailure("Role", "The role cannot be found") });
            }

            if (role.Type != ServerRoleType.Custom)
            {
                throw new ValidationException(new[] { new ValidationFailure("Type", "This role cannot be deleted") });
            }

            await ValidateUserHasPermissionAsync(serverId, userId, ServerPermissionType.DeleteRoles, ct);

            await serverRoleSaver.DeleteAsync(role, ct);
        }

        public async Task<IEnumerable<ServerPermissionType>> GetRolePermissionsAsync(Guid serverId, Guid roleId, Guid userId, CancellationToken ct)
        {
            ServerRole? role = await permissionsRepository.GetServerRoleByIdAsync(serverId, roleId, ct);
            if (role == null)
            {
                throw new ValidationException(new[] { new ValidationFailure("Role", "The role cannot be found") });
            }

            await ValidateUserHasPermissionAsync(serverId, userId, ServerPermissionType.ModifyRoles, ct);

            if (role.Type == ServerRoleType.Admin)
            {
                return AllPermissions;
            }

            return (await permissionsRepository.GetRolePermissionsByIdAsync(roleId, ct))?.Select(x => x.Permission).ToList() ?? [];
        }

        public async Task<IEnumerable<RolePermissionDto>> UpdateRolePermissionsAsync(UpdateRolePermissionsRequest request, Guid serverId, Guid roleId, Guid userId, CancellationToken ct)
        {
            ServerRole? role = await permissionsRepository.GetServerRoleByIdAsync(serverId, roleId, ct);
            if (role == null)
            {
                throw new ValidationException(new[] { new ValidationFailure("Role", "The role cannot be found") });
            }

            if (role.Type == ServerRoleType.Admin)
            {
                throw new ValidationException(new[] { new ValidationFailure("Type", "This role cannot be modified") });
            }

            await ValidateUserHasPermissionAsync(serverId, userId, ServerPermissionType.ModifyRoles, ct);

            var rolePermissions = (await permissionsRepository.GetRolePermissionsByIdAsync(roleId, ct))
                .Select(x => x.Permission)
                .ToList();
            var userPermissions = await GetUserPermissionsInServerByIdAsync(serverId, userId, ct);

            // Filter existing permissions
            var toAddPermissions = request.AddPermissions.Except(rolePermissions).ToList();
            var toRemovePermissions = request.RemovePermissions.Intersect(rolePermissions).ToList();

            // Filter only user permissions
            toAddPermissions = FilterUserPermissions(userPermissions, toAddPermissions);
            toRemovePermissions = FilterUserPermissions(userPermissions, toRemovePermissions);

            await permissionsRepository.UpdateRolePermissionsAsync(roleId, toAddPermissions, toRemovePermissions, ct);

            return await permissionsRepository.GetRolePermissionsByIdAsync(roleId, ct);
        }

        public async Task<MemberRoleDto> AddMemberToRoleAsync(AddMemberToRoleRequest request, Guid serverId, Guid roleId, Guid userId, CancellationToken ct)
        {
            await ValidateUserHasPermissionAsync(serverId, userId, ServerPermissionType.AssignRoles, ct);

            // Get Role

            var role = await permissionsRepository.GetServerRoleByIdAsync(serverId, roleId, ct);
            if (role == null)
            {
                throw new ValidationException(new[] { new ValidationFailure("Role", "The role cannot be found") });
            }

            await ValidateUserCanModifyRole(serverId, userId, role, ct);

            // The member must belong to THIS server. Otherwise a member of another server could get a role of this one.
            if (!await permissionsRepository.IsActiveServerMemberAsync(serverId, request.ServerMemberId, ct))
            {
                throw new ValidationException(new[] { new ValidationFailure("Member", "The member is not part of this server") });
            }

            if (await permissionsRepository.GetMemberRoleByMemberId(roleId, request.ServerMemberId, ct) != null)
            {
                throw new ValidationException(new[] { new ValidationFailure("Member", "The member already has this role") });
            }

            var memberRole = Persistable.CreateNew<MemberRole>();
            memberRole.ServerMemberId = request.ServerMemberId;
            memberRole.ServerRoleId = roleId;

            await memberRoleSaver.SaveAsync(memberRole, ct);

            return memberRole.ToDto();
        }

        public async Task RemoveMemberFromRoleAsync(Guid serverId, Guid roleId, Guid memberId, Guid userId, CancellationToken ct)
        {
            await ValidateUserHasPermissionAsync(serverId, userId, ServerPermissionType.AssignRoles, ct);

            // Get Role 
            var role = await permissionsRepository.GetServerRoleByIdAsync(serverId, roleId, ct);
            if (role == null)
            {
                throw new ValidationException(new[] { new ValidationFailure("Role", "The role cannot be found") });
            }

            await ValidateUserCanModifyRole(serverId, userId, role, ct);

            // The owner of the server is always Admin
            if (role.Type == ServerRoleType.Admin && await permissionsRepository.IsServerOwnerMemberAsync(serverId, memberId, ct))
            {
                throw new ValidationException(new[] { new ValidationFailure("Member", "The owner of the server cannot be removed from the Admin role") });
            }

            var memberRole = await permissionsRepository.GetMemberRoleByMemberId(role.Id, memberId, ct);
            if (memberRole == null)
            {
                throw new ValidationException(new[] { new ValidationFailure("Member", "The member is not part of this role") });
            }

            await memberRoleSaver.DeleteAsync(memberRole, ct);
        }

        public async Task<PageResult<MemberRoleDto>> GetMembersInRoleAsync(PageRequest request, Guid serverId, Guid roleId, Guid userId, CancellationToken ct)
        {
            await ValidateUserHasPermissionAsync(serverId, userId, ServerPermissionType.ModifyRoles, ct);

            var role = await permissionsRepository.GetServerRoleByIdAsync(serverId, roleId, ct);
            if (role == null)
            {
                throw new ValidationException(new[] { new ValidationFailure("Role", "The role cannot be found") });
            }

            var members = await permissionsRepository.GetMembersInRoleAsync(request, serverId, roleId, ct);

            foreach (var member in members.Items)
            {
                if (member.ProfilePicture != null)
                {
                    member.ProfilePicture.Url = await mediaUrlService.GetViewUrlAsync(member.ProfilePicture.MediaFileId, member.ProfilePicture.ContentType, member.ProfilePicture.FileName) ?? "";
                }
            }

            return members;
        }

        public async Task<PageResult<ServerMemberDto>> GetMembersNotInRoleAsync(PageRequest request, Guid serverId, Guid roleId, Guid userId, CancellationToken ct)
        {
            await ValidateUserHasPermissionAsync(serverId, userId, ServerPermissionType.ModifyRoles, ct);

            var role = await permissionsRepository.GetServerRoleByIdAsync(serverId, roleId, ct);
            if (role == null)
            {
                throw new ValidationException(new[] { new ValidationFailure("Role", "The role cannot be found") });
            }

            var members = await permissionsRepository.GetMembersNotInRoleAsync(request, serverId, roleId, ct);

            foreach (var member in members.Items)
            {
                if (member.ProfilePicture != null)
                {
                    member.ProfilePicture.Url = await mediaUrlService.GetViewUrlAsync(member.ProfilePicture.MediaFileId, member.ProfilePicture.ContentType, member.ProfilePicture.FileName) ?? "";
                }
            }

            return members;
        }

        /// <summary>
        /// Returns True if the user has the permission in the server
        /// </summary>
        /// <param name="serverId"></param>
        /// <param name="userId"></param>
        /// <param name="permission"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        public async Task<bool> UserHasPermissionAsync(Guid serverId, Guid userId, ServerPermissionType permission, CancellationToken ct)
        {
            var userPermissions = await GetUserPermissionsInServerByIdAsync(serverId, userId, ct);
            return userPermissions.Any(x => x == permission);
        }

        /// <summary>
        /// Throws a Forbidden exception if the user doesn't have the permission in the server
        /// </summary>
        /// <param name="serverId"></param>
        /// <param name="userId"></param>
        /// <param name="permission"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        /// <exception cref="ForbiddenException"></exception>
        public async Task ValidateUserHasPermissionAsync(Guid serverId, Guid userId, ServerPermissionType permission, CancellationToken ct)
        {
            if (!await UserHasPermissionAsync(serverId, userId, permission, ct))
            {
                throw new ForbiddenException(permission);
            }
        }

        private static List<ServerPermissionType> FilterUserPermissions(IEnumerable<ServerPermissionType> userPermissions, IEnumerable<ServerPermissionType> permissions)
        {
            return userPermissions.Intersect(permissions).ToList();
        }

        private async Task ValidateUserCanModifyRole(Guid serverId, Guid userId, ServerRole role, CancellationToken ct)
        {
            // Check if the user has the same permissions as the role
            // Only Admins can add/remove other Admins
            if (role.Type == ServerRoleType.Admin)
            {
                if (!await permissionsRepository.IsUserAServerAdmin(serverId, userId, ct))
                {
                    throw new ForbiddenException("Cannot modify the Admin role");
                }
            }
            else
            {
                var rolePermissions = (await permissionsRepository.GetRolePermissionsByIdAsync(role.Id, ct))
                    .Select(x => x.Permission).ToList();
                var userPermissions = await GetUserPermissionsInServerByIdAsync(serverId, userId, ct);
                List<ServerPermissionType> missingPermissions = rolePermissions.Except(userPermissions).ToList();

                if (missingPermissions.Count > 0)
                {
                    throw new ForbiddenException("Cannot modify this role");
                }
            }
        }

        public async Task ValidateUserCanKickMemberAsync(Guid serverId, Guid userId, Guid serverMemberId, Guid memberUserId, CancellationToken ct)
        {
            await ValidateUserHasPermissionAsync(serverId, userId, ServerPermissionType.KickMembers, ct);

            // The owner of the server cannot be kicked, not even by another Admin
            if (await permissionsRepository.IsServerOwnerMemberAsync(serverId, serverMemberId, ct))
            {
                throw new ValidationException(new[] { new ValidationFailure("Member", "The owner of the server cannot be kicked") });
            }

            // Only Admins can kick other Admins
            var userIsAdmin = await permissionsRepository.IsUserAServerAdmin(serverId, userId, ct);
            if (userIsAdmin)
            {
                return;
            }

            if (await permissionsRepository.IsUserAServerAdmin(serverId, memberUserId, ct))
            {
                throw new ForbiddenException("Cannot kick an Admin");
            }

            // Same rule as modifying a role: the member cannot have any permission the user lacks
            var memberPermissions = await permissionsRepository.GetUserPermissionsInServerAsync(serverId, memberUserId, ct);
            var userPermissions = await permissionsRepository.GetUserPermissionsInServerAsync(serverId, userId, ct);
            if (memberPermissions.Except(userPermissions).Any())
            {
                throw new ForbiddenException("Cannot kick a member with permissions you do not have");
            }
        }

        public Task RemoveMemberFromAllRolesAsync(Guid serverMemberId, DbTransaction tx, CancellationToken ct)
        {
            ArgumentNullException.ThrowIfNull(tx);
            return permissionsRepository.RemoveMemberFromAllRolesAsync(serverMemberId, tx, ct);
        }

        public async Task CreateDefaultServerRoles(Guid serverId, Guid memberId, DbTransaction tx, CancellationToken ct)
        {
            // Admin role
            var adminRole = Persistable.CreateNew<ServerRole>();
            adminRole.Name = "Admin";
            adminRole.ChatServerId = serverId;
            adminRole.Type = ServerRoleType.Admin;
            await serverRoleSaver.SaveAsync(adminRole, tx, ct);

            // Default role
            var defaultRole = Persistable.CreateNew<ServerRole>();
            defaultRole.Name = "Member";
            defaultRole.ChatServerId = serverId;
            defaultRole.Type = ServerRoleType.Default;
            await serverRoleSaver.SaveAsync(defaultRole, tx, ct);

            // Default role permission
            var rolePermission = Persistable.CreateNew<RolePermission>();
            rolePermission.ServerRoleId = defaultRole.Id;
            rolePermission.Permission = ServerPermissionType.SendMessages;
            await permissionsSaver.SaveAsync(rolePermission, tx, ct);

            // Admin member
            var adminMember = Persistable.CreateNew<MemberRole>();
            adminMember.ServerMemberId = memberId;
            adminMember.ServerRoleId = adminRole.Id;
            await memberRoleSaver.SaveAsync(adminMember, tx, ct);

            // Default member 
            var defaultMember = Persistable.CreateNew<MemberRole>();
            defaultMember.ServerMemberId = memberId;
            defaultMember.ServerRoleId = defaultRole.Id;
            await memberRoleSaver.SaveAsync(defaultMember, tx, ct);
        }

        public async Task AddMemberToDefaultRole(Guid serverId, Guid memberId, DbTransaction tx, CancellationToken ct)
        {
            var defaultRole = await permissionsRepository.GetServerDefaultRoleAsync(serverId, ct);
            if (defaultRole == null) return;

            var defaultMember = Persistable.CreateNew<MemberRole>();
            defaultMember.ServerMemberId = memberId;
            defaultMember.ServerRoleId = defaultRole.Id;
            await memberRoleSaver.SaveAsync(defaultMember, tx, ct);
        }
    }
}
