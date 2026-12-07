using HootOut.Contracts.Permissions.Enums;

namespace HootOut.Contracts.Permissions.Dtos
{
    public sealed record MemberPermissionsDto
    {
        public bool IsAdmin { get; set; }
        public IEnumerable<ServerPermissionType> Permissions { get; set; } = Enumerable.Empty<ServerPermissionType>();
    }
}
