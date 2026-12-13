using FluentValidation;
using System;
using System.Collections.Generic;
using System.Text;

namespace HootOut.Contracts.ServerStickers.Requests
{
    public sealed record UpdateServerStickerRequest
    {
        public string Name { get; set; } = string.Empty;

        public void Validate() => new UpdateServerStickerRequestValidator().ValidateAndThrow(this);
    }

    public class UpdateServerStickerRequestValidator : AbstractValidator<UpdateServerStickerRequest>
    {
        public UpdateServerStickerRequestValidator()
        {
            RuleFor(x => x.Name)
                .Must(ServerStickerLimits.IsValidName)
                .WithMessage("The name must have between 2 and 30 characters");
        }
    }
}
