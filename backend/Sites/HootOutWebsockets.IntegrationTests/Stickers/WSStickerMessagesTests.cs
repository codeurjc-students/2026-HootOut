using Autofac;
using FluentAssertions;
using HootOut.ChatMessages.Services;
using HootOut.CommonIntegrationTests.Services;
using HootOut.Contracts.ChatMessage.Enums;
using HootOut.Contracts.ChatMessage.Requests;
using HootOut.Contracts.Common.Saver;
using HootOut.Contracts.ServerStickers.Dtos;
using HootOut.Contracts.ServerStickers.Requests;
using HootOut.Contracts.ServerStickers.Services;
using HootOut.Contracts.WebSockets.Dtos;
using HootOut.Contracts.WebSockets.Handlers;
using HootOut.HootOutWebsockets.IntegrationTests.Common;
using HootOut.MediaFiles.Entities;

namespace HootOut.HootOutWebsockets.IntegrationTests.Stickers
{
    /// <summary>
    /// A sticker is a message of its own, of type Sticker with its sticker and no text: the ack and the broadcast carry the sticker
    /// with its URL, so that the clients can draw it without asking for it.
    /// </summary>
    [Collection("IntegrationTests")]
    public class WSStickerMessagesTests : WSTestBase, IClassFixture<WebSocketServerFixture>, IClassFixture<TestContaineRabbitConnectionFactory>
    {
        private readonly IServerStickerService stickerService;
        private readonly ISaver<MediaFile> mediaFileSaver;

        public WSStickerMessagesTests(WebSocketServerFixture serverFixture, TestContaineRabbitConnectionFactory rabbitConnectionFactory)
            : base(serverFixture, rabbitConnectionFactory)
        {
            stickerService = container.Resolve<IServerStickerService>();
            mediaFileSaver = container.Resolve<ISaver<MediaFile>>();
        }

        [Fact]
        public async Task ChannelMessage_WithSticker_AckAndBroadcastCarryTheSticker()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateUserAsync("stickerOwner");
            var member = await CreateUserAsync("stickerMember");
            var (serverId, conversationId) = await CreateServerWithChannelAsync(owner, ct);
            await AddMemberAsync(serverId, owner, member, ct);
            var owl = await CreateStickerAsync(serverId, owner, "Happy owl", ct);

            await using var ownerSocket = await ConnectAsync(owner, ct);
            await using var memberSocket = await ConnectAsync(member, ct);
            await SubscribeAsync(ownerSocket, conversationId, ct);
            await SubscribeAsync(memberSocket, conversationId, ct);

            // A member without permissions on the stickers can send them
            var message = StickerMessage(conversationId, owl.Id);
            var ack = await memberSocket.SendWithAckAsync(message, ct);
            ack.Type.Should().Be(WSHandlerType.Ack);
            ack.Error.Should().BeNull();
            var saved = ReadChatMessage(ack);
            AssertOwl(saved, owl);

            var received = await ExpectChatMessageAsync(ownerSocket, conversationId, "", member, ct);
            received.Id.Should().Be(saved.Id);
            AssertOwl(received, owl);

            var messages = await GetMessagesOldestFirstAsync(conversationId, ct, reader: owner);
            AssertOwl(messages.Should().ContainSingle().Subject, owl);
        }

        [Fact]
        public async Task ChannelMessage_WithStickerOfAnotherServer_RejectedAndNotBroadcast()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateUserAsync("stickerOwner2");
            var member = await CreateUserAsync("stickerMember2");
            var (serverId, conversationId) = await CreateServerWithChannelAsync(owner, ct);
            await AddMemberAsync(serverId, owner, member, ct);
            var (otherServerId, _) = await CreateServerWithChannelAsync(owner, ct, "other server");
            var foreign = await CreateStickerAsync(otherServerId, owner, "foreign", ct);

            await using var ownerSocket = await ConnectAsync(owner, ct);
            await using var memberSocket = await ConnectAsync(member, ct);
            await SubscribeAsync(ownerSocket, conversationId, ct);
            await SubscribeAsync(memberSocket, conversationId, ct);

            var error = await SendExpectingErrorAsync(ownerSocket, StickerMessage(conversationId, foreign.Id), ct);
            error.Should().Be(ChatMessageService.UnknownStickerMessage);

            // The next message is the one that is valid: the rejected one was not broadcast
            await SendChatMessageAsync(ownerSocket, conversationId, "valid", ct);
            await ExpectChatMessageAsync(memberSocket, conversationId, "valid", owner, ct);
            (await GetMessagesOldestFirstAsync(conversationId, ct)).Select(x => x.Content).Should().Equal("valid");
        }

        [Fact]
        public async Task ChannelMessage_StickerWithText_Rejected()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateUserAsync("stickerOwner3");
            var (serverId, conversationId) = await CreateServerWithChannelAsync(owner, ct);
            var owl = await CreateStickerAsync(serverId, owner, "owl", ct);

            await using var ownerSocket = await ConnectAsync(owner, ct);
            await SubscribeAsync(ownerSocket, conversationId, ct);

            var error = await SendExpectingErrorAsync(ownerSocket,
                ChatMessage(conversationId, new CreateChatMessageRequest { Type = ChatMessageType.Sticker, StickerId = owl.Id, Content = "hoot" }, Guid.NewGuid()), ct);
            error.Should().Be(CreateChatMessageRequestValidator.StickerAloneMessage);
            (await GetMessagesOldestFirstAsync(conversationId, ct)).Should().BeEmpty();
        }

        [Fact]
        public async Task DirectMessage_WithSticker_Rejected()
        {
            var ct = TestContext.Current.CancellationToken;
            var userA = await CreateUserAsync("stickerDmA");
            var userB = await CreateUserAsync("stickerDmB");
            var (_, dmConversationId) = await MakeFriendsAsync(userA, userB, ct);
            var (serverId, _) = await CreateServerWithChannelAsync(userA, ct);
            var owl = await CreateStickerAsync(serverId, userA, "owl", ct);

            await using var socketA = await ConnectAsync(userA, ct);
            await SubscribeAsync(socketA, dmConversationId, ct);

            var error = await SendExpectingErrorAsync(socketA, StickerMessage(dmConversationId, owl.Id), ct);
            error.Should().Be(ChatMessageService.StickersOnlyInServersMessage);
            (await GetMessagesOldestFirstAsync(dmConversationId, ct)).Should().BeEmpty();
        }

        private static WebSocketMessageDto StickerMessage(Guid conversationId, Guid stickerId)
            => ChatMessage(conversationId, new CreateChatMessageRequest { Type = ChatMessageType.Sticker, StickerId = stickerId }, Guid.NewGuid());

        private static void AssertOwl(HootOut.Contracts.ChatMessage.Dtos.ChatMessageDto message, ServerStickerDto owl)
        {
            message.Content.Should().BeEmpty();
            message.Type.Should().Be(ChatMessageType.Sticker);
            message.Sticker.Should().NotBeNull();
            message.Sticker!.Id.Should().Be(owl.Id);
            message.Sticker.Name.Should().Be(owl.Name);
            message.Sticker.Url.Should().NotBeNullOrWhiteSpace();
        }

        private async Task<ServerStickerDto> CreateStickerAsync(Guid serverId, TestUser user, string name, CancellationToken ct)
        {
            var mediaFile = Persistable.CreateNew<MediaFile>();
            mediaFile.FileName = $"sticker-{mediaFile.Id}.png";
            mediaFile.Checksum = Guid.NewGuid().ToString("N");
            mediaFile.ContentType = "image/png";
            mediaFile.BytesSize = 1024;
            mediaFile.Url = $"http://localhost/media/{mediaFile.Id}";
            mediaFile.OwnerId = user.Id;
            await mediaFileSaver.SaveAsync(mediaFile, ct);

            return await stickerService.CreateServerStickerAsync(new CreateServerStickerRequest { Name = name, MediaFileId = mediaFile.Id }, serverId, user.Id, ct);
        }
    }
}
