using System;
using System.Collections.Generic;
using System.Text;

namespace HootOut.Contracts.Permissions.Dtos
{
    public class MemberRoleDto
    {
        public Guid Id { get; set; }
        public Guid ServerRoleId { get; set; }
        public Guid ServerMemberId { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime ModifiedAt { get; set; }
    }
}
