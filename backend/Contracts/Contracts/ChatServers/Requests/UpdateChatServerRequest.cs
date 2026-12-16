using FluentValidation;
using System;
using System.Collections.Generic;
using System.Text;

namespace HootOut.Contracts.ChatServers.Requests
{
    public sealed record UpdateChatServerRequest
    {
        public string Name { get; set; } = string.Empty;
        public Guid? ProfilePictureId { get; set; }
        public void Validate() => new UpdateChatServerRequestValidator().ValidateAndThrow(this);
    }

    public class UpdateChatServerRequestValidator : AbstractValidator<UpdateChatServerRequest>
    {
        public UpdateChatServerRequestValidator()
        {
            RuleFor(x => x.Name).NotEmpty().MinimumLength(5).MaximumLength(50);
            RuleFor(x => x.ProfilePictureId).NotEqual(Guid.Empty).WithMessage("Invalid profile picture file");
        }
    }
}
