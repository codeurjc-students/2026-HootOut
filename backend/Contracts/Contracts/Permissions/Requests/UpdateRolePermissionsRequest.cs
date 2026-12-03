using HootOut.Contracts.Permissions.Dtos;
using HootOut.Contracts.Permissions.Enums;

namespace HootOut.Contracts.Permissions.Requests
{
    public sealed record UpdateRolePermissionsRequest
    {
        public IEnumerable<ServerPermissionType> AddPermissions { get; set; } = Enumerable.Empty<ServerPermissionType>();
        public IEnumerable<ServerPermissionType> RemovePermissions { get; set; } = Enumerable.Empty<ServerPermissionType>();
    }
}
