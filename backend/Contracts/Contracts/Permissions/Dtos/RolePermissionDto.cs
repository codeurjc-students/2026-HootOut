using HootOut.Contracts.Permissions.Enums;

namespace HootOut.Contracts.Permissions.Dtos
{
    public sealed record RolePermissionDto
    {
        public Guid Id { get; set; }
        public ServerPermissionType Permission { get; set; }
    }
}
