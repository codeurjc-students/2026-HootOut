using HootOut.Contracts.Permissions.Enums;

namespace HootOut.Contracts.Permissions.Dtos
{
    public sealed record ServerRoleDto
    {
        public Guid Id { get; set; }
        public Guid ChatServerId { get; set; }
        public string Name { get; set; } = String.Empty;
        public ServerRoleType Type { get; set; } 
        public DateTime CreatedAt { get; set; }
        public DateTime ModifiedAt { get; set; }
    }
}
