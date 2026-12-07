namespace HootOut.Contracts.Permissions.Requests
{
    public sealed record AddMemberToRoleRequest
    {
        public Guid ServerMemberId { get; set; }
    }
}
