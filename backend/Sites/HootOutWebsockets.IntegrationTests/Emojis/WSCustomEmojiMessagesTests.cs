using Autofac;
using FluentAssertions;
using HootOut.ChatMessages.Services;
using HootOut.CommonIntegrationTests.Services;
using HootOut.Contracts.Common.Saver;
using HootOut.Contracts.ServerEmojis;
using HootOut.Contracts.ServerEmojis.Dtos;
using HootOut.Contracts.ServerEmojis.Requests;
using HootOut.Contracts.ServerEmojis.Services;
using HootOut.HootOutWebsockets.IntegrationTests.Common;
using HootOut.MediaFiles.Entities;

namespace HootOut.HootOutWebsockets.IntegrationTests.Emojis
{
    /// <summary>
    /// Custom emojis travel as &lt;:name:id&gt; tokens: the message is saved as it is, and the ack and the broadcast
    /// carry the emojis of the content with their URLs, so that the clients can draw them without asking for them.
    /// </summary>
    [Collection("IntegrationTests")]
    public class WSCustomEmojiMessagesTests : WSTestBase, IClassFixture<WebSocketServerFixture>, IClassFixture<TestContaineRabbitConnectionFactory>
    {
        private readonly IServerEmojiService emojiService;
        private readonly ISaver<MediaFile> mediaFileSaver;

        public WSCustomEmojiMessagesTests(WebSocketServerFixture serverFixture, TestContaineRabbitConnectionFactory rabbitConnectionFactory)
            : base(serverFixture, rabbitConnectionFactory)
        {
            emojiService = container.Resolve<IServerEmojiService>();
            mediaFileSaver = container.Resolve<ISaver<MediaFile>>();
        }

        [Fact]
        public async Task ChannelMessage_WithCustomEmojis_AckAndBroadcastCarryTheEmojis()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateUserAsync("customOwner");
            var member = await CreateUserAsync("customMember");
            var (serverId, conversationId) = await CreateServerWithChannelAsync(owner, ct);
            await AddMemberAsync(serverId, owner, member, ct);
            var owl = await CreateEmojiAsync(serverId, owner, "owl", ct);
            var content = $"hoot {CustomEmojiTokens.Format("owl", owl.Id)} 😀";

            await using var ownerSocket = await ConnectAsync(owner, ct);
            await using var memberSocket = await ConnectAsync(member, ct);
            await SubscribeAsync(ownerSocket, conversationId, ct);
            await SubscribeAsync(memberSocket, conversationId, ct);

            // A member without permissions on the emojis can use them
            var saved = await SendChatMessageAsync(memberSocket, conversationId, content, ct);
            AssertOwl(saved.CustomEmojis, owl);

            var received = await ExpectChatMessageAsync(ownerSocket, conversationId, content, member, ct);
            received.Id.Should().Be(saved.Id);
            AssertOwl(received.CustomEmojis, owl);

            var messages = await GetMessagesOldestFirstAsync(conversationId, ct, reader: owner);
            messages.Should().ContainSingle().Which.Content.Should().Be(content);
            AssertOwl(messages[0].CustomEmojis, owl);
        }

        [Fact]
        public async Task ChannelMessage_WithEmojiOfAnotherServer_RejectedAndNotBroadcast()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateUserAsync("customOwner2");
            var member = await CreateUserAsync("customMember2");
            var (serverId, conversationId) = await CreateServerWithChannelAsync(owner, ct);
            await AddMemberAsync(serverId, owner, member, ct);
            var (otherServerId, _) = await CreateServerWithChannelAsync(owner, ct, "other server");
            var foreign = await CreateEmojiAsync(otherServerId, owner, "foreign", ct);
            var owl = await CreateEmojiAsync(serverId, owner, "owl", ct);

            await using var ownerSocket = await ConnectAsync(owner, ct);
            await using var memberSocket = await ConnectAsync(member, ct);
            await SubscribeAsync(ownerSocket, conversationId, ct);
            await SubscribeAsync(memberSocket, conversationId, ct);

            var error = await SendExpectingErrorAsync(ownerSocket,
                ChatMessage(conversationId, $"{CustomEmojiTokens.Format("owl", owl.Id)} {CustomEmojiTokens.Format("foreign", foreign.Id)}", Guid.NewGuid()), ct);
            error.Should().Be(ChatMessageService.UnknownCustomEmojiMessage);

            // The next message is the one that is valid: the rejected one was not broadcast
            var valid = CustomEmojiTokens.Format("owl", owl.Id);
            await SendChatMessageAsync(ownerSocket, conversationId, valid, ct);
            await ExpectChatMessageAsync(memberSocket, conversationId, valid, owner, ct);

            (await GetMessagesOldestFirstAsync(conversationId, ct)).Select(x => x.Content).Should().Equal(valid);
        }

        [Fact]
        public async Task DirectMessage_WithCustomEmoji_Rejected()
        {
            var ct = TestContext.Current.CancellationToken;
            var userA = await CreateUserAsync("customDmA");
            var userB = await CreateUserAsync("customDmB");
            var (_, dmConversationId) = await MakeFriendsAsync(userA, userB, ct);
            var (serverId, _) = await CreateServerWithChannelAsync(userA, ct);
            var owl = await CreateEmojiAsync(serverId, userA, "owl", ct);

            await using var socketA = await ConnectAsync(userA, ct);
            await SubscribeAsync(socketA, dmConversationId, ct);

            var error = await SendExpectingErrorAsync(socketA, ChatMessage(dmConversationId, CustomEmojiTokens.Format("owl", owl.Id), Guid.NewGuid()), ct);
            error.Should().Be(ChatMessageService.CustomEmojisOnlyInServersMessage);

            // As text it is a normal message
            var saved = await SendChatMessageAsync(socketA, dmConversationId, ":owl:", ct);
            saved.CustomEmojis.Should().BeEmpty();
            (await GetMessagesOldestFirstAsync(dmConversationId, ct)).Select(x => x.Content).Should().Equal(":owl:");
        }

        private static void AssertOwl(List<CustomEmojiDto> customEmojis, ServerEmojiDto owl)
        {
            var emoji = customEmojis.Should().ContainSingle().Subject;
            emoji.Id.Should().Be(owl.Id);
            emoji.Name.Should().Be("owl");
            emoji.Url.Should().NotBeNullOrWhiteSpace();
        }

        private async Task<ServerEmojiDto> CreateEmojiAsync(Guid serverId, TestUser user, string name, CancellationToken ct)
        {
            var mediaFile = Persistable.CreateNew<MediaFile>();
            mediaFile.FileName = $"emoji-{mediaFile.Id}.png";
            mediaFile.Checksum = Guid.NewGuid().ToString("N");
            mediaFile.ContentType = "image/png";
            mediaFile.BytesSize = 1024;
            mediaFile.Url = $"http://localhost/media/{mediaFile.Id}";
            mediaFile.OwnerId = user.Id;
            await mediaFileSaver.SaveAsync(mediaFile, ct);

            return await emojiService.CreateServerEmojiAsync(new CreateServerEmojiRequest { Name = name, MediaFileId = mediaFile.Id }, serverId, user.Id, ct);
        }
    }
}
