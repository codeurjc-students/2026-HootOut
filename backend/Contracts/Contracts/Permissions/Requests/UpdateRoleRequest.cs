namespace HootOut.Contracts.Permissions.Requests
{
    public sealed record UpdateRoleRequest
    {
        public string Name { get; set; } = string.Empty;
    }
}
