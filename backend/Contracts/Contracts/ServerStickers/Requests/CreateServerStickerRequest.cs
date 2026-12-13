using FluentValidation;
using System;
using System.Collections.Generic;
using System.Text;

namespace HootOut.Contracts.ServerStickers.Requests
{
    public sealed record CreateServerStickerRequest
    {
        public string Name { get; set; } = string.Empty;
        public Guid MediaFileId { get; set; }

        public void Validate() => new CreateServerStickerRequestValidator().ValidateAndThrow(this);
    }

    public class CreateServerStickerRequestValidator : AbstractValidator<CreateServerStickerRequest>
    {
        public CreateServerStickerRequestValidator()
        {
            RuleFor(x => x.Name)
                .Must(ServerStickerLimits.IsValidName)
                .WithMessage("The name must have between 2 and 30 characters");
            RuleFor(x => x.MediaFileId).NotEmpty();
        }
    }
}
