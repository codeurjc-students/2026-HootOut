using FluentValidation;
using FluentValidation.Results;
using HootOut.ChatMessages.Entities;
using HootOut.ChatMessages.Mappers;
using HootOut.ChatMessages.Repositories;
using HootOut.CommonDomain.FileStorage;
using HootOut.Contracts.ChatConversations.Enums;
using HootOut.Contracts.ChatConversations.Services;
using HootOut.Contracts.ChatMessage.Dtos;
using HootOut.Contracts.ChatMessage.Enums;
using HootOut.Contracts.ChatMessage.Requests;
using HootOut.Contracts.ChatMessage.Services;
using HootOut.Contracts.ChatServers.Services;
using HootOut.Contracts.Common;
using HootOut.Contracts.Common.Saver;
using HootOut.Contracts.Friends.Services;
using HootOut.Contracts.ServerEmojis;
using HootOut.Contracts.ServerEmojis.Dtos;
using HootOut.Contracts.ServerEmojis.Services;
using HootOut.Contracts.ServerStickers.Dtos;
using HootOut.Contracts.ServerStickers.Services;

namespace HootOut.ChatMessages.Services
{
    public class ChatMessageService : IChatMessageService
    {

        private readonly ISaver<ChatMessage> saver;
        private readonly ISaver<ChatMessageSticker> stickerSaver;
        private readonly IChatMessageRepository search;
        private readonly IChatMessageAttachmentService attachmentService;
        private readonly IChatServerService chatServerService;
        private readonly IFriendsService friendsService;
        private readonly IChatConversationsService chatConversationsService;
        private readonly IMediaUrlService mediaUrlService;
        private readonly IServerEmojiService serverEmojiService;
        private readonly IServerStickerService serverStickerService;

        public ChatMessageService(
            ISaver<ChatMessage> saver,
            IChatMessageRepository search,
            IChatMessageAttachmentService attachmentService,
            IChatServerService chatServerService,
            IFriendsService friendsService,
            IChatConversationsService chatConversationsService,
            IMediaUrlService mediaUrlService,
            IServerEmojiService serverEmojiService,
            IServerStickerService serverStickerService,
            ISaver<ChatMessageSticker> stickerSaver
            )
        {
            this.saver = saver ?? throw new ArgumentNullException(nameof(saver));
            this.search = search ?? throw new ArgumentNullException(nameof(search));
            this.attachmentService = attachmentService ?? throw new ArgumentNullException(nameof(attachmentService));
            this.chatServerService = chatServerService ?? throw new ArgumentNullException(nameof(chatServerService));
            this.friendsService = friendsService ?? throw new ArgumentNullException(nameof(friendsService));
            this.chatConversationsService = chatConversationsService ?? throw new ArgumentNullException(nameof(chatConversationsService));
            this.mediaUrlService = mediaUrlService ?? throw new ArgumentNullException(nameof(mediaUrlService));
            this.serverEmojiService = serverEmojiService ?? throw new ArgumentNullException(nameof(serverEmojiService));
            this.serverStickerService = serverStickerService ?? throw new ArgumentNullException(nameof(serverStickerService));
            this.stickerSaver = stickerSaver ?? throw new ArgumentNullException(nameof(stickerSaver));
        }
        public async Task<PageResult<ChatMessageDto>> GetMessagesByConversationIdAsync(Guid conversationId, Guid userId, Guid? next, int pageSize = 10, CancellationToken ct = default)
        {
            if (Guid.Empty == conversationId)
            {
                throw new ValidationException(new[] { new ValidationFailure("Conversation", "The conversation is required") });
            }

            // Same rule as subscribing through WebSockets: only who can receive the messages can read them
            await ValidateUserCanReceiveMessagesInConversationAsync(conversationId, userId, ct);

            var messages = await search.SearchMessagesByConversationIdAsync(conversationId, next, pageSize, ct);

            foreach (var message in messages.Items)
            {
                await attachmentService.SetAttachmentsUrl(message.Attachments, ct);
                var authorPicture = message?.Author?.ProfilePicture;
                if (authorPicture != null)
                {
                    authorPicture.Url = await mediaUrlService.GetViewUrlAsync(authorPicture.MediaFileId, authorPicture.ContentType, authorPicture.FileName) ?? "";
                }
            }

            await SetCustomEmojisAsync(conversationId, messages.Items, ct);
            await SetStickersAsync(conversationId, messages.Items, ct);

            return messages;
        }

        public async Task<ChatMessageDto> CreateChatMessageAsync(CreateChatMessageRequest request, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            request.Validate();

            await ValidateUserCanSendMessagesInConversationAsync(request.ChatConversationId, request.AuthorId, ct);
            await attachmentService.ValidateAttachmentsAsync(request.AuthorId, request.Attachments, ct);
            var customEmojis = await ValidateCustomEmojisAsync(request.ChatConversationId, request.Content, ct);
            var sticker = request.Type == ChatMessageType.Sticker
                ? await ValidateStickerAsync(request.ChatConversationId, request.StickerId!.Value, ct)
                : null;

            ChatMessage chatMessage = Persistable.CreateNew<ChatMessage>();
            chatMessage.Content = request.Content;
            chatMessage.ChatConversationId = request.ChatConversationId;
            chatMessage.AuthorId = request.AuthorId;
            chatMessage.Type = request.Type;

            await saver.SaveAsync(chatMessage, ct);
            if (sticker != null)
            {
                var messageSticker = Persistable.CreateNew<ChatMessageSticker>();
                messageSticker.MessageId = chatMessage.Id;
                messageSticker.StickerId = sticker.Id;
                await stickerSaver.SaveAsync(messageSticker, ct);
            }
            ChatMessageDto messageDto = chatMessage.ToDto();
            messageDto.CustomEmojis = customEmojis.ToList();
            messageDto.Sticker = sticker;

            if (request != null && request.Attachments.Any())
            {
                messageDto.Attachments = (await attachmentService.CreateMessageAttachments(chatMessage.Id, request.Attachments, ct)).ToList();
            }

            return messageDto;
        }

        /// <summary>
        /// Throws a <see cref="ValidationException"/> with <see cref="CannotAccessConversationMessage"/> if the user
        /// cannot read or write in the conversation: it does not exist, it is a direct conversation and they are not
        /// friends, or it is a channel and the user is not a member of its server.
        /// Used before saving a message and before subscribing to a conversation through WebSockets.
        /// </summary>
        public async Task ValidateUserCanReceiveMessagesInConversationAsync(Guid conversationId, Guid userId, CancellationToken ct = default)
        {
            var conversation = await chatConversationsService.GetChatConversationByIdAsync(conversationId, ct);
            if (conversation == null)
            {
                throw new ValidationException(new[] { new ValidationFailure("Conversation", "Cannot receive a message in this conversation", conversationId) });
            }

            try
            {
                switch (conversation.ConversationType)
                {
                    case ChatConversationType.Channel:
                        await chatServerService.ValidateUserCanReceiveMessageAsync(conversationId, userId, ct);
                        break;
                    case ChatConversationType.Direct:
                        await friendsService.ValidateUserCanReceiveMessageAsync(conversationId, userId, ct);
                        break;
                    default:
                        throw new ValidationException(new[] { new ValidationFailure("Conversation", "Invalid conversation type") });
                }
            }
            catch (ValidationException)
            {
                // Same message for every case: it does not reveal if the conversation exists or internal ids
                throw new ValidationException(new[] { new ValidationFailure("Conversation", "Cannot receive a message in this conversation", conversationId) });
            }
        }

        /// <summary>
        /// Throws a <see cref="ValidationException"/> with <see cref="CannotAccessConversationMessage"/> if the user
        /// cannot read or write in the conversation: it does not exist, it is a direct conversation and they are not
        /// friends, or it is a channel and the user is not a member of its server.
        /// Used before saving a message and before subscribing to a conversation through WebSockets.
        /// </summary>
        public async Task ValidateUserCanSendMessagesInConversationAsync(Guid conversationId, Guid userId, CancellationToken ct = default)
        {
            var conversation = await chatConversationsService.GetChatConversationByIdAsync(conversationId, ct);
            if (conversation == null)
            {
                throw new ValidationException(new[] { new ValidationFailure("Conversation", "Cannot send a message to this conversation", conversationId) });
            }

            try
            {
                switch (conversation.ConversationType)
                {
                    case ChatConversationType.Channel:
                        await chatServerService.ValidateUserCanSendMessageAsync(conversationId, userId, ct);
                        break;
                    case ChatConversationType.Direct:
                        await friendsService.ValidateUserCanSendMessageAsync(conversationId, userId, ct);
                        break;
                    default:
                        throw new ValidationException(new[] { new ValidationFailure("Conversation", "Invalid conversation type") });
                }
            }
            catch (ValidationException)
            {
                // Same message for every case: it does not reveal if the conversation exists or internal ids.
                // A ForbiddenException (member without SendMessages) is not caught: the user is told which permission is missing.
                throw new ValidationException(new[] { new ValidationFailure("Conversation", "Cannot send a message to this conversation", conversationId) });
            }
        }

        /// <summary>
        /// The custom emojis of the content, which must all belong to the server of the channel and exist.
        /// Custom emojis cannot be used in a direct conversation.
        /// </summary>
        private async Task<IReadOnlyList<CustomEmojiDto>> ValidateCustomEmojisAsync(Guid conversationId, string? content, CancellationToken ct)
        {
            var ids = CustomEmojiTokens.ParseIds(content);
            if (ids.Count == 0)
            {
                return [];
            }

            var conversation = await chatConversationsService.GetChatConversationByIdAsync(conversationId, ct);
            if (conversation?.ConversationType != ChatConversationType.Channel)
            {
                throw new ValidationException(new[] { new ValidationFailure("Content", CustomEmojisOnlyInServersMessage) });
            }

            var emojis = await serverEmojiService.GetConversationEmojisAsync(conversationId, ids, ct);
            if (emojis.Count != ids.Count)
            {
                throw new ValidationException(new[] { new ValidationFailure("Content", UnknownCustomEmojiMessage) });
            }

            return emojis;
        }

        /// <summary>Adds to each message the custom emojis of its content that still exist, with one query for the whole page.</summary>
        private async Task SetCustomEmojisAsync(Guid conversationId, IEnumerable<ChatMessageDto> messages, CancellationToken ct)
        {
            var idsByMessage = messages
                .Select(message => (message, ids: CustomEmojiTokens.ParseIds(message.Content)))
                .Where(x => x.ids.Count > 0)
                .ToList();
            if (idsByMessage.Count == 0)
            {
                return;
            }

            var emojis = (await serverEmojiService.GetConversationEmojisAsync(conversationId, idsByMessage.SelectMany(x => x.ids), ct))
                .ToDictionary(x => x.Id);

            foreach (var (message, ids) in idsByMessage)
            {
                message.CustomEmojis = ids.Where(emojis.ContainsKey).Select(id => emojis[id]).ToList();
            }
        }

        /// <summary>
        /// The sticker of the message, which must belong to the server of the channel and exist.
        /// Stickers cannot be sent in a direct conversation.
        /// </summary>
        private async Task<MessageStickerDto> ValidateStickerAsync(Guid conversationId, Guid stickerId, CancellationToken ct)
        {
            var conversation = await chatConversationsService.GetChatConversationByIdAsync(conversationId, ct);
            if (conversation?.ConversationType != ChatConversationType.Channel)
            {
                throw new ValidationException(new[] { new ValidationFailure("StickerId", StickersOnlyInServersMessage) });
            }

            var stickers = await serverStickerService.GetConversationStickersAsync(conversationId, [stickerId], ct);
            return stickers.SingleOrDefault()
                ?? throw new ValidationException(new[] { new ValidationFailure("StickerId", UnknownStickerMessage) });
        }

        /// <summary>Adds to each message its sticker if it still exists, with one query for the whole page.</summary>
        private async Task SetStickersAsync(Guid conversationId, IEnumerable<ChatMessageDto> messages, CancellationToken ct)
        {
            var withSticker = messages.Where(x => x.Type == ChatMessageType.Sticker).ToList();
            if (withSticker.Count == 0)
            {
                return;
            }

            var stickers = await serverStickerService.GetMessagesStickersAsync(conversationId, withSticker.Select(x => x.Id), ct);

            foreach (var message in withSticker)
            {
                message.Sticker = stickers.GetValueOrDefault(message.Id);
            }
        }

        public const string StickersOnlyInServersMessage = "Stickers can only be sent in the channels of their server";
        public const string UnknownStickerMessage = "The sticker does not belong to this server";
        public const string CustomEmojisOnlyInServersMessage = "Custom emojis can only be used in the channels of their server";
        public const string UnknownCustomEmojiMessage = "The message has an emoji that does not belong to this server";
    }
}
