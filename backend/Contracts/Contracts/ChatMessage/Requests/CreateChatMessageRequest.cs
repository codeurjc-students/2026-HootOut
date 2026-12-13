using FluentValidation;
using HootOut.Contracts.ChatMessage.Enums;

namespace HootOut.Contracts.ChatMessage.Requests
{
    public class CreateChatMessageRequest
    {
        public Guid ChatConversationId { get; set; }
        public Guid AuthorId { get; set; }
        public string Content { get; set; } = string.Empty;
        public IEnumerable<CreateChatAttachmentRequest> Attachments { get; set; } = Enumerable.Empty<CreateChatAttachmentRequest>();
        /// <summary>Text when it is not sent.</summary>
        public ChatMessageType Type { get; set; } = ChatMessageType.Text;
        /// <summary>Only for the type Sticker: a sticker of the server of the channel. The message has no text nor attachments.</summary>
        public Guid? StickerId { get; set; }

        public void Validate() => new CreateChatMessageRequestValidator().ValidateAndThrow(this);
    }

    public class CreateChatMessageRequestValidator : AbstractValidator<CreateChatMessageRequest>
    {
        public const string EmptyMessage = "The message must have content or attachments";
        public const string StickerAloneMessage = "A message with a sticker cannot have text nor attachments";
        public const string StickerRequiredMessage = "A sticker message needs the sticker";
        public const string StickerOnlyInStickerMessages = "Only a sticker message can have a sticker";

        public CreateChatMessageRequestValidator()
        {
            RuleFor(x => x.Content).MaximumLength(6000);
            RuleFor(x => x.ChatConversationId).NotEmpty();
            RuleFor(x => x.AuthorId).NotEmpty();
            RuleFor(x => x.Attachments).NotNull();
            RuleForEach(x => x.Attachments).ChildRules(attachment =>
            {
                attachment.RuleFor(x => x.MediaFileId).NotEmpty();
            });

            RuleFor(x => x.Type).IsInEnum();

            // Text: it needs text, attachments or both, and no sticker
            When(x => x.Type == ChatMessageType.Text, () =>
            {
                RuleFor(x => x)
                    .Must(x => !string.IsNullOrWhiteSpace(x.Content) || (x.Attachments != null && x.Attachments.Any()))
                    .WithName("Content")
                    .WithMessage(EmptyMessage);
                RuleFor(x => x.StickerId)
                    .Null()
                    .WithMessage(StickerOnlyInStickerMessages);
            });

            // Sticker: only the sticker
            When(x => x.Type == ChatMessageType.Sticker, () =>
            {
                RuleFor(x => x.StickerId)
                    .Must(id => id.HasValue && id.Value != Guid.Empty)
                    .WithMessage(StickerRequiredMessage);
                RuleFor(x => x)
                    .Must(x => string.IsNullOrWhiteSpace(x.Content) && (x.Attachments == null || !x.Attachments.Any()))
                    .WithName("StickerId")
                    .WithMessage(StickerAloneMessage);
            });
        }
    }
}
