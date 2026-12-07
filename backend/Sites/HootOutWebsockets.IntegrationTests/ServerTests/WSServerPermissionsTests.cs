using FluentAssertions;
using HootOut.CommonIntegrationTests.Permissions;
using HootOut.CommonIntegrationTests.Services;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Contracts.Permissions.Requests;
using HootOut.Contracts.WebSockets.Handlers;
using HootOut.HootOutWebsockets.IntegrationTests.Common;

namespace HootOut.HootOutWebsockets.IntegrationTests.ServerTests
{
    /// <summary>
    /// Permissions over WebSockets: SendMessages is needed to write in a channel, but any member
    /// (with or without permissions) can subscribe and receive the messages of the server.
    /// </summary>
    [Collection("IntegrationTests")]
    public class WSServerPermissionsTests : WSTestBase, IClassFixture<WebSocketServerFixture>, IClassFixture<TestContaineRabbitConnectionFactory>
    {
        private const string MissingSendMessagesError = "Missing permission: SendMessages";

        private readonly ServerPermissionsTestHelper permissions;

        public WSServerPermissionsTests(WebSocketServerFixture serverFixture, TestContaineRabbitConnectionFactory rabbitConnectionFactory)
            : base(serverFixture, rabbitConnectionFactory)
        {
            permissions = new ServerPermissionsTestHelper(container);
        }

        [Fact]
        public async Task NewMember_HasSendMessagesByDefault_CanSendAndReceive()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, member, _, conversationId) = await CreateServerWithMemberAsync(ct);
            await using var ownerSocket = await ConnectAsync(owner, ct);
            await using var memberSocket = await ConnectAsync(member, ct);
            await SubscribeAsync(ownerSocket, conversationId, ct);
            await SubscribeAsync(memberSocket, conversationId, ct);

            await SendChatMessageAsync(memberSocket, conversationId, "hello from member", ct);
            await ExpectChatMessageAsync(ownerSocket, conversationId, "hello from member", member, ct);
        }

        /// <summary>A member without any permission can subscribe and receive the messages, but cannot send.</summary>
        [Fact]
        public async Task MemberWithoutPermissions_CanSubscribeAndReceive_ButCannotSend()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, member, serverId, conversationId) = await CreateServerWithMemberAsync(ct);
            await permissions.RemoveAllPermissionsAsync(serverId, owner.Id, member.Id, ct);
            await using var ownerSocket = await ConnectAsync(owner, ct);
            await using var memberSocket = await ConnectAsync(member, ct);
            await SubscribeAsync(ownerSocket, conversationId, ct);

            // Subscribe works without permissions
            var ack = await SubscribeAsync(memberSocket, conversationId, ct);
            ack.Type.Should().Be(WSHandlerType.Ack);
            ack.Error.Should().BeNull();

            // Receives the messages of the owner
            await SendChatMessageAsync(ownerSocket, conversationId, "for everyone", ct);
            await ExpectChatMessageAsync(memberSocket, conversationId, "for everyone", owner, ct);

            // Cannot send
            (await SendExpectingErrorAsync(memberSocket, ChatMessage(conversationId, "not allowed", Guid.NewGuid()), ct))
                .Should().Be(MissingSendMessagesError);

            // Nothing was broadcast nor saved
            (await ownerSocket.NoMessageWithinAsync(TimeSpan.FromMilliseconds(300))).Should().BeTrue();
            (await GetMessagesOldestFirstAsync(conversationId, ct)).Select(x => x.Content).Should().Equal("for everyone");
        }

        [Fact]
        public async Task MemberWithoutDefaultRole_WithCustomSendMessagesRole_CanSend()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, member, serverId, conversationId) = await CreateServerWithMemberAsync(ct);
            await permissions.RemoveAllPermissionsAsync(serverId, owner.Id, member.Id, ct);
            await permissions.GrantPermissionsAsync(serverId, owner.Id, member.Id, ct, ServerPermissionType.SendMessages);
            await using var memberSocket = await ConnectAsync(member, ct);

            await SendChatMessageAsync(memberSocket, conversationId, "allowed again", ct);
        }

        [Fact]
        public async Task SendMessagesRemovedWhileConnected_NextMessageIsRejected_ButKeepsReceiving()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, member, serverId, conversationId) = await CreateServerWithMemberAsync(ct);
            await using var ownerSocket = await ConnectAsync(owner, ct);
            await using var memberSocket = await ConnectAsync(member, ct);
            await SubscribeAsync(ownerSocket, conversationId, ct);
            await SubscribeAsync(memberSocket, conversationId, ct);
            await SendChatMessageAsync(memberSocket, conversationId, "before", ct);
            await ExpectChatMessageAsync(ownerSocket, conversationId, "before", member, ct);

            // The SendMessages permission is removed from the Member role
            var defaultRole = await permissions.GetRoleByTypeAsync(serverId, owner.Id, ServerRoleType.Default, ct);
            await permissions.PermissionsService.UpdateRolePermissionsAsync(
                new UpdateRolePermissionsRequest { RemovePermissions = [ServerPermissionType.SendMessages] }, serverId, defaultRole.Id, owner.Id, ct);

            (await SendExpectingErrorAsync(memberSocket, ChatMessage(conversationId, "after", Guid.NewGuid()), ct)).Should().Be(MissingSendMessagesError);

            // The Admin can still send and the member still receives
            await SendChatMessageAsync(ownerSocket, conversationId, "admin message", ct);
            await ExpectChatMessageAsync(memberSocket, conversationId, "admin message", owner, ct);
        }

        /// <summary>The member can send in server A but has no permissions in server B: it can only receive in B.</summary>
        [Fact]
        public async Task SendMessagesInOneServer_DoesNotAllowSendingInAnother()
        {
            var ct = TestContext.Current.CancellationToken;
            var (ownerA, member, _, conversationA) = await CreateServerWithMemberAsync(ct);
            var ownerB = await CreateUserAsync("owner-b");
            var (serverB, conversationB) = await CreateServerWithChannelAsync(ownerB, ct, "server B");
            await AddMemberAsync(serverB, ownerB, member, ct);
            await permissions.RemoveAllPermissionsAsync(serverB, ownerB.Id, member.Id, ct);

            await using var ownerBSocket = await ConnectAsync(ownerB, ct);
            await using var memberSocket = await ConnectAsync(member, ct);
            await SubscribeAsync(ownerBSocket, conversationB, ct);
            await SubscribeAsync(memberSocket, conversationB, ct);

            await SendChatMessageAsync(memberSocket, conversationA, "in A", ct);
            (await SendExpectingErrorAsync(memberSocket, ChatMessage(conversationB, "in B", Guid.NewGuid()), ct)).Should().Be(MissingSendMessagesError);

            await SendChatMessageAsync(ownerBSocket, conversationB, "from owner B", ct);
            await ExpectChatMessageAsync(memberSocket, conversationB, "from owner B", ownerB, ct);
        }

        /// <summary>Being the owner (Admin) of another server does not give anything here: it is not even a member.</summary>
        [Fact]
        public async Task AdminOfOtherServer_NotAMember_CannotSubscribeOrSend()
        {
            var ct = TestContext.Current.CancellationToken;
            var (_, _, _, conversationId) = await CreateServerWithMemberAsync(ct);
            var outsider = await CreateUserAsync("outsider");
            await CreateServerWithChannelAsync(outsider, ct, "own server");
            await using var socket = await ConnectAsync(outsider, ct);

            var subscribe = await socket.SendAndGetReplyAsync(new() { Id = Guid.NewGuid(), Type = WSHandlerType.Subscribe, Channel = conversationId.ToString() }, ct);
            subscribe.Type.Should().Be(WSHandlerType.Error);
            subscribe.Error.Should().Be(CannotSubscribeError);

            (await SendExpectingErrorAsync(socket, ChatMessage(conversationId, "intruder", Guid.NewGuid()), ct)).Should().Be(CannotSendMessageError);
        }

        private async Task<(TestUser owner, TestUser member, Guid serverId, Guid conversationId)> CreateServerWithMemberAsync(CancellationToken ct)
        {
            var owner = await CreateUserAsync($"owner-{Guid.NewGuid():N}"[..20]);
            var member = await CreateUserAsync($"member-{Guid.NewGuid():N}"[..20]);
            var (serverId, conversationId) = await CreateServerWithChannelAsync(owner, ct);
            await AddMemberAsync(serverId, owner, member, ct);
            return (owner, member, serverId, conversationId);
        }
    }
}
