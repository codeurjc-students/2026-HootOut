using HootOut.Contracts.ChatMessage.Enums;
using HootOut.Contracts.Common.Saver;

namespace HootOut.ChatMessages.Entities
{
    public class ChatMessage : Persistable
    {
        public Guid AuthorId { get; set; }
        public Guid ChatConversationId { get; set; }
        public string Content { get; set; } = string.Empty;
        public ChatMessageType Type { get; set; } = ChatMessageType.Text;
    }
}
