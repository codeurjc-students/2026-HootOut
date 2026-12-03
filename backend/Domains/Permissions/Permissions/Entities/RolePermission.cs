using HootOut.Contracts.Common.Saver;
using HootOut.Contracts.Permissions.Enums;

namespace HootOut.Permissions.Entities
{
    public sealed class RolePermission : Persistable
    {
        public Guid ServerRoleId { get; set; }
        public ServerPermissionType Permission { get; set; }
    }
}
