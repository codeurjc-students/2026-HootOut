using FluentValidation;
using HootOut.Contracts.Common.Enums;

namespace HootOut.Contracts.ChatServers.Requests
{
    public sealed record UpdateServerInvitationRequest
    {
        public InvitationStatus Status { get; set; }
        public void Validate() => new UpdateServerInvitationRequestValidator().ValidateAndThrow(this);
    }

    public class UpdateServerInvitationRequestValidator : AbstractValidator<UpdateServerInvitationRequest>
    {
        public UpdateServerInvitationRequestValidator()
        {
            RuleFor(x => x.Status).NotEmpty().IsInEnum();
        }
    }
}
