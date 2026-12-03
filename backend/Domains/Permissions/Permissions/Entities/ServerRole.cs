using HootOut.Contracts.Common.Saver;
using HootOut.Contracts.Permissions.Enums;

namespace HootOut.Permissions.Entities
{
    public sealed class ServerRole : Persistable
    {
        public string Name { get; set; } = string.Empty;
        public Guid ChatServerId { get; set; } 
        public ServerRoleType Type { get; set; } = ServerRoleType.Custom;
    }
}
