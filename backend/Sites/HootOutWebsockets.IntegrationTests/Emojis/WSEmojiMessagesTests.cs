using FluentAssertions;
using HootOut.CommonIntegrationTests.Services;
using HootOut.HootOutWebsockets.IntegrationTests.Common;

namespace HootOut.HootOutWebsockets.IntegrationTests.Emojis
{
    /// <summary>
    /// Unicode emojis are plain text: they must arrive, be broadcast and be saved exactly as they were sent.
    /// </summary>
    [Collection("IntegrationTests")]
    public class WSEmojiMessagesTests : WSTestBase, IClassFixture<WebSocketServerFixture>, IClassFixture<TestContaineRabbitConnectionFactory>
    {
        // 😀 is outside the Basic Multilingual Plane: 2 UTF-16 units, 4 bytes in UTF-8
        private const string Grinning = "😀";

        public WSEmojiMessagesTests(WebSocketServerFixture serverFixture, TestContaineRabbitConnectionFactory rabbitConnectionFactory)
            : base(serverFixture, rabbitConnectionFactory)
        {
        }

        public static TheoryData<string> EmojiContents => new()
        {
            "😀",                               // Only an emoji
            "hello 👋 how are you? 😄",          // Emojis with text
            "👍🏽 👋🏿",                           // Skin tone modifiers
            "👨‍👩‍👧‍👦 🏳️‍🌈 🧑‍💻",                      // ZWJ sequences
            "🇪🇸 🇯🇵 🏴󠁧󠁢󠁳󠁣󠁴󠁿",                         // Flags: regional indicators and tag sequence
            "❤️ ☺️ 1️⃣",                          // Variation selectors and keycap
            "ñandú 💬 日本語 🍣",                  // Emojis with other non ASCII text
        };

        [Theory]
        [MemberData(nameof(EmojiContents))]
        public async Task ChannelMessage_WithEmojis_SentReceivedAndSavedAsTheyAre(string content)
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateUserAsync("emojiOwner");
            var member = await CreateUserAsync("emojiMember");
            var (serverId, conversationId) = await CreateServerWithChannelAsync(owner, ct);
            await AddMemberAsync(serverId, owner, member, ct);

            await using var ownerSocket = await ConnectAsync(owner, ct);
            await using var memberSocket = await ConnectAsync(member, ct);
            await SubscribeAsync(ownerSocket, conversationId, ct);
            await SubscribeAsync(memberSocket, conversationId, ct);

            // The ack carries the saved message with the same content
            var saved = await SendChatMessageAsync(ownerSocket, conversationId, content, ct);

            var received = await ExpectChatMessageAsync(memberSocket, conversationId, content, owner, ct);
            received.Id.Should().Be(saved.Id);

            var messages = await GetMessagesOldestFirstAsync(conversationId, ct, reader: member);
            messages.Should().ContainSingle().Which.Content.Should().Be(content);
        }

        [Fact]
        public async Task DirectMessage_WithEmojis_SentReceivedAndSavedAsTheyAre()
        {
            var ct = TestContext.Current.CancellationToken;
            var userA = await CreateUserAsync("emojiA");
            var userB = await CreateUserAsync("emojiB");
            var (_, conversationId) = await MakeFriendsAsync(userA, userB, ct);
            const string content = "see you 👋 🎉 👨‍👩‍👧";

            await using var socketA = await ConnectAsync(userA, ct);
            await using var socketB = await ConnectAsync(userB, ct);
            await SubscribeAsync(socketA, conversationId, ct);
            await SubscribeAsync(socketB, conversationId, ct);

            var saved = await SendChatMessageAsync(socketA, conversationId, content, ct);
            var received = await ExpectChatMessageAsync(socketB, conversationId, content, userA, ct);
            received.Id.Should().Be(saved.Id);

            (await GetMessagesOldestFirstAsync(conversationId, ct, reader: userB))
                .Should().ContainSingle().Which.Content.Should().Be(content);
        }

        /// <summary>
        /// The limit of 6000 counts UTF-16 units, as .NET strings do: an emoji outside the BMP counts as 2.
        /// </summary>
        [Fact]
        public async Task ContentLimit_CountsEmojisAsUtf16Units()
        {
            var ct = TestContext.Current.CancellationToken;
            var userA = await CreateUserAsync("emojiLimitA");
            var userB = await CreateUserAsync("emojiLimitB");
            var (_, conversationId) = await MakeFriendsAsync(userA, userB, ct);

            await using var socketA = await ConnectAsync(userA, ct);

            // 3000 emojis = 6000 UTF-16 units: the limit itself is valid
            var atLimit = string.Concat(Enumerable.Repeat(Grinning, 3000));
            atLimit.Length.Should().Be(6000);
            var saved = await SendChatMessageAsync(socketA, conversationId, atLimit, ct);
            saved.Content.Should().Be(atLimit);

            // One more character goes over it
            await SendExpectingErrorAsync(socketA, ChatMessage(conversationId, atLimit + "a", Guid.NewGuid()), ct);

            (await GetMessagesOldestFirstAsync(conversationId, ct)).Select(x => x.Content).Should().Equal(atLimit);
        }
    }
}
