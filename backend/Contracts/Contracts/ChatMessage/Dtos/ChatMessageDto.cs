using HootOut.Contracts.ChatMessage.Enums;
using HootOut.Contracts.ServerEmojis.Dtos;
using HootOut.Contracts.ServerStickers.Dtos;
using HootOut.Contracts.Users.Dtos;

namespace HootOut.Contracts.ChatMessage.Dtos
{
    public class ChatMessageDto
    {
        public Guid Id { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime ModifiedAt { get; set; }
        public UserDto? Author { get; set; }
        public string? Content { get; set; }
        public Guid ChatConversationId { get; set; }
        public List<ChatMessageAttachmentDto> Attachments { get; set; } = new();
        /// <summary>The custom emojis of the content that still exist, with signed URLs. A token without its emoji here is shown as text.</summary>
        public List<CustomEmojiDto> CustomEmojis { get; set; } = new();
        public ChatMessageType Type { get; set; } = ChatMessageType.Text;
        /// <summary>The sticker of a message of type Sticker, with a signed URL. Null when the sticker was deleted.</summary>
        public MessageStickerDto? Sticker { get; set; }
    }
}
