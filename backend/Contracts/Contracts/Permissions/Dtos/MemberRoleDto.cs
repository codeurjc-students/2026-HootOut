using HootOut.Contracts.Common.Dto;
using HootOut.Contracts.Users.Dtos;

namespace HootOut.Contracts.Permissions.Dtos
{
    public class MemberRoleDto
    {
        public Guid Id { get; set; }
        public Guid ServerRoleId { get; set; }
        public Guid ServerMemberId { get; set; }
        public Guid? UserId { get; set; }
        public PictureDto? ProfilePicture { get; set; }
        public string? Username { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime ModifiedAt { get; set; }
    }
}
