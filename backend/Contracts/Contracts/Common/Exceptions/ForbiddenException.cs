using HootOut.Contracts.Permissions.Enums;

namespace HootOut.Contracts.Common.Exceptions
{
    public sealed class ForbiddenException : Exception
    {
        public ServerPermissionType? RequiredPermission { get; }

        public ForbiddenException(string message) : base(message) { }
        public ForbiddenException(ServerPermissionType permission) : base($"Missing permission: {Enum.GetName(permission)}")
        {
            RequiredPermission = permission;
        }
    }
}
