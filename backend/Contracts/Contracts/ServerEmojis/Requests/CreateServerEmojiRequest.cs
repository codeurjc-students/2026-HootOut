using FluentValidation;

namespace HootOut.Contracts.ServerEmojis.Requests
{
    public sealed record CreateServerEmojiRequest
    {
        public string Name { get; set; } = string.Empty;
        public Guid MediaFileId { get; set; }

        public void Validate() => new CreateServerEmojiRequestValidator().ValidateAndThrow(this);
    }

    public class CreateServerEmojiRequestValidator : AbstractValidator<CreateServerEmojiRequest>
    {
        public CreateServerEmojiRequestValidator()
        {
            RuleFor(x => x.Name)
                .NotEmpty()
                .Matches(ServerEmojiLimits.NamePattern)
                .WithMessage("The name must have between 2 and 32 letters, numbers or underscores");
            RuleFor(x => x.MediaFileId).NotEmpty();
        }
    }
}
