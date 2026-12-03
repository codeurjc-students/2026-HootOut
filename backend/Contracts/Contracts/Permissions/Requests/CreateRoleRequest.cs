namespace HootOut.Contracts.Permissions.Requests
{
    public sealed record CreateRoleRequest
    { 
        public string Name { get; set; } = string.Empty;
    }
}
