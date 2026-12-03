using HootOut.Contracts.Permissions.Dtos;
using HootOut.Permissions.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace HootOut.Permissions.Mappers
{
    public static class MemberRoleToDto
    {
        public static MemberRoleDto ToDto(this MemberRole memberRole)
        {
            return new MemberRoleDto
            {
                Id = memberRole.Id,
                ServerRoleId = memberRole.ServerRoleId, 
                ServerMemberId = memberRole.ServerMemberId, 
                CreatedAt = memberRole.CreatedAt,
                ModifiedAt = memberRole.ModifiedAt,
            };
        }
    }
}
