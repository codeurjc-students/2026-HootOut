using HootOut.Contracts.Common.Saver;

namespace HootOut.Permissions.Entities
{
    public sealed class MemberRole : Persistable
    {
        public Guid ServerRoleId { get; set; }
        public Guid ServerMemberId { get; set; }
    }
}
