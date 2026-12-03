using HootOut.Contracts.Friends.Dtos;
using HootOut.Contracts.Permissions.Dtos;
using HootOut.Permissions.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace HootOut.Permissions.Mappers
{
    public static class ServerRoleToDto
    {
        public static ServerRoleDto ToDto(this ServerRole serverRole)
        {
            return new ServerRoleDto
            {
                Id = serverRole.Id,
                ChatServerId = serverRole.ChatServerId,
                Name = serverRole.Name,
                Type = serverRole.Type,
                CreatedAt = serverRole.CreatedAt,
                ModifiedAt = serverRole.ModifiedAt,
            };
        }
    }
}
