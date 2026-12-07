
using HootOut.Contracts.ChatMessage.Dtos;
using HootOut.Contracts.ChatMessage.Requests;
using HootOut.Contracts.Common;

namespace HootOut.Contracts.ChatMessage.Services
{
    public interface IChatMessageService
    {
        Task<ChatMessageDto> CreateChatMessageAsync(CreateChatMessageRequest request, CancellationToken ct = default);
        /// <summary>
        /// Messages of the conversation. Throws a ValidationException if the user cannot receive messages in it
        /// (it is not a member of the server of the channel, or not one of the two friends of the direct conversation).
        /// </summary>
        Task<PageResult<ChatMessageDto>> GetMessagesByConversationIdAsync(Guid conversationId, Guid userId, Guid? next = null, int pageSize = 10, CancellationToken ct = default);
        Task ValidateUserCanReceiveMessagesInConversationAsync(Guid conversationId, Guid userId, CancellationToken ct = default);
        Task ValidateUserCanSendMessagesInConversationAsync(Guid conversationId, Guid userId, CancellationToken ct);
    }
}
