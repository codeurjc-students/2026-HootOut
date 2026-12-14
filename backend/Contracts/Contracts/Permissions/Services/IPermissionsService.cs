using HootOut.Contracts.ChatServers.Dtos;
using HootOut.Contracts.Common;
using HootOut.Contracts.Permissions.Dtos;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Contracts.Permissions.Requests;
using System.Data.Common;

namespace HootOut.Contracts.Permissions.Services
{
    public interface IPermissionsService
    {
        Task<ServerRoleDto> CreateServerRoleAsync(CreateRoleRequest request, Guid serverId, Guid userId, CancellationToken ct);
        Task<ServerRoleDto> UpdateServerRoleAsync(UpdateRoleRequest request, Guid serverId, Guid roleId, Guid userId, CancellationToken ct);
        Task DeleteServerRoleAsync(Guid serverId, Guid roleId, Guid userId, CancellationToken ct);
        Task<ServerRoleDto?> GetServerRoleAsync(Guid serverId, Guid roleId, Guid userId, CancellationToken ct);
        Task AddMemberToDefaultRole(Guid serverId, Guid memberId, DbTransaction tx, CancellationToken ct);
        Task<PageResult<ServerRoleDto>> GetServerRolesAsync(PageRequest request, Guid serverId, Guid userId, CancellationToken ct);
        Task<MemberRoleDto> AddMemberToRoleAsync(AddMemberToRoleRequest request, Guid serverId, Guid roleId, Guid userId, CancellationToken ct);
        Task RemoveMemberFromRoleAsync(Guid serverId, Guid roleId, Guid memberId, Guid userId, CancellationToken ct);
        Task<PageResult<MemberRoleDto>> GetMembersInRoleAsync(PageRequest request, Guid serverId, Guid roleId, Guid userId, CancellationToken ct);
        Task<PageResult<ServerMemberDto>> GetMembersNotInRoleAsync(PageRequest request, Guid serverId, Guid roleId, Guid userId, CancellationToken ct);
        Task<IEnumerable<ServerPermissionType>> GetRolePermissionsAsync(Guid serverId, Guid roleId, Guid userId, CancellationToken ct);
        Task<IEnumerable<RolePermissionDto>> UpdateRolePermissionsAsync(UpdateRolePermissionsRequest request, Guid serverId, Guid roleId, Guid userId, CancellationToken ct);
        Task<IEnumerable<ServerPermissionType>> GetUserPermissionsInServerByIdAsync(Guid serverId, Guid userId, CancellationToken ct);

        /// <summary>
        /// Throws a Forbidden exception if the user doesn't have the permission in the server
        /// </summary>
        /// <param name="serverId"></param>
        /// <param name="userId"></param>
        /// <param name="permission"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        /// <exception cref="ForbiddenException"></exception>
        Task ValidateUserHasPermissionAsync(Guid serverId, Guid userId, ServerPermissionType permission, CancellationToken ct);

        /// <summary>
        /// Returns True if the user has the permission in the server, but doesn't throw an exception
        /// </summary>
        /// <param name="serverId"></param>
        /// <param name="userId"></param>
        /// <param name="permission"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        Task<bool> UserHasPermissionAsync(Guid serverId, Guid userId, ServerPermissionType permission, CancellationToken ct);
        Task CreateDefaultServerRoles(Guid serverId, Guid memberId, DbTransaction tx, CancellationToken ct);

        /// <summary>
        /// Checks that the user can kick the member <paramref name="serverMemberId"/> (of the user <paramref name="memberUserId"/>):
        /// the user has <see cref="ServerPermissionType.KickMembers"/>, the member is not the owner, only Admins kick Admins,
        /// and the member does not have any permission that the user lacks (the same rule as modifying a role).
        /// </summary>
        /// <exception cref="ForbiddenException"></exception>
        Task ValidateUserCanKickMemberAsync(Guid serverId, Guid userId, Guid serverMemberId, Guid memberUserId, CancellationToken ct);

        /// <summary>Removes the member from every role, inside the transaction of the kick.</summary>
        Task RemoveMemberFromAllRolesAsync(Guid serverMemberId, DbTransaction tx, CancellationToken ct);
    }
}
