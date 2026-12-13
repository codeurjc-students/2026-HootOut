using FluentValidation;

namespace HootOut.Contracts.ServerEmojis.Requests
{
    public sealed record UpdateServerEmojiRequest
    {
        public string Name { get; set; } = string.Empty;

        public void Validate() => new UpdateServerEmojiRequestValidator().ValidateAndThrow(this);
    }

    public class UpdateServerEmojiRequestValidator : AbstractValidator<UpdateServerEmojiRequest>
    {
        public UpdateServerEmojiRequestValidator()
        {
            RuleFor(x => x.Name)
                .NotEmpty()
                .Matches(ServerEmojiLimits.NamePattern)
                .WithMessage("The name must have between 2 and 32 letters, numbers or underscores");
        }
    }
}
