using Microsoft.AspNetCore.Mvc;

namespace HootOut.Contracts.Permissions.Requests
{
    public sealed record RemoveMemberFromRoleRequest
    {
        public Guid ServerMemberId { get; set; }
    }
}
