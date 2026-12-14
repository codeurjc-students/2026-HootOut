using HootOut.Contracts.ChatServers.Dtos;
using HootOut.Contracts.Common;
using HootOut.Contracts.Permissions.Dtos;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Permissions.Entities;
using System.Data.Common;

namespace HootOut.Permissions.Repositories
{
    public interface IPermissionsRepository
    {
        Task<ServerRoleDto?> GetServerRoleByServerIdAndName(Guid serverId, string name, CancellationToken ct);
        Task<ServerRole?> GetServerRoleByIdAsync(Guid serverId, Guid roleId, CancellationToken ct);
        Task<ServerRole?> GetServerDefaultRoleAsync(Guid serverId, CancellationToken ct);
        Task<PageResult<ServerRoleDto>> GetServerRolesAsync(PageRequest request, Guid serverId, CancellationToken ct);
        Task<IEnumerable<RolePermissionDto>> GetRolePermissionsByIdAsync(Guid roleId, CancellationToken ct);
        Task<IEnumerable<ServerPermissionType>> GetUserPermissionsInServerAsync(Guid serverId, Guid userId, CancellationToken ct);
        Task UpdateRolePermissionsAsync(Guid roleId, IEnumerable<ServerPermissionType> addPermissions, IEnumerable<ServerPermissionType> removePermissions, CancellationToken ct);
        Task<bool> IsUserAServerAdmin(Guid serverId, Guid userId, CancellationToken ct);
        /// <summary>True if the server member exists, belongs to the server and has not left it.</summary>
        Task<bool> IsActiveServerMemberAsync(Guid serverId, Guid serverMemberId, CancellationToken ct);
        /// <summary>True if the server member is the owner of the server.</summary>
        Task<bool> IsServerOwnerMemberAsync(Guid serverId, Guid serverMemberId, CancellationToken ct);
        /// <summary>Soft deletes every active role of the member, inside <paramref name="tx"/>.</summary>
        Task RemoveMemberFromAllRolesAsync(Guid serverMemberId, DbTransaction tx, CancellationToken ct);
        Task<MemberRole?> GetMemberRoleByMemberId(Guid roleId, Guid serverMemberId, CancellationToken ct);
        Task<PageResult<MemberRoleDto>> GetMembersInRoleAsync(PageRequest request, Guid serverId, Guid roleId, CancellationToken ct);
        Task<PageResult<ServerMemberDto>> GetMembersNotInRoleAsync(PageRequest request, Guid serverId, Guid roleId, CancellationToken ct);
    }
}
