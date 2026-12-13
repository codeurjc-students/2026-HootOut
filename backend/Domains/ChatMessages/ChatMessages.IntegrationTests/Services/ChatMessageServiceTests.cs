using Autofac;
using FluentAssertions;
using FluentValidation;
using HootOut.ChatChannels.Entities;
using HootOut.ChatMessages.Services;
using HootOut.CommonDomain.DefaultValues;
using HootOut.CommonDomain.FileStorage;
using HootOut.CommonDomain.Persistence;
using HootOut.CommonIntegrationTests.Permissions;
using HootOut.CommonIntegrationTests.PostgreSQL;
using HootOut.CommonIntegrationTests.S3;
using HootOut.Contracts.ChatChannels.Requests;
using HootOut.Contracts.ChatChannels.Services;
using HootOut.Contracts.ChatMessage.Dtos;
using HootOut.Contracts.ChatMessage.Enums;
using HootOut.Contracts.ChatMessage.Requests;
using HootOut.Contracts.ChatMessage.Services;
using HootOut.Contracts.ChatServers.Dtos;
using HootOut.Contracts.ChatServers.Requests;
using HootOut.Contracts.ChatServers.Services;
using HootOut.Contracts.Common;
using HootOut.Contracts.Common.Exceptions;
using HootOut.Contracts.Common.Saver;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Contracts.Permissions.Requests;
using HootOut.Contracts.ServerEmojis;
using HootOut.Contracts.ServerEmojis.Requests;
using HootOut.Contracts.ServerEmojis.Services;
using HootOut.Contracts.ServerStickers.Dtos;
using HootOut.Contracts.ServerStickers.Requests;
using HootOut.Contracts.ServerStickers.Services;
using HootOut.Contracts.Users.Dtos;
using HootOut.MediaFiles.Entities;
using HootOut.Users.Entities;
using Moq;

namespace HootOut.ChatMessages.IntegrationTests.Services
{
    [Collection("IntegrationTests")]
    public class ChatMessageServiceTests : IClassFixture<PostgresTestContainer>, IClassFixture<TestS3Container>, IAsyncLifetime
    {
        private IContainer container;
        private ClearAllTables clearTables;
        private IChatMessageService chatMessageService;
        private IChatServerService chatServerService;
        private ISaver<ChatChannel> channelSaver;
        private ISaver<UserInfo> userSaver;
        private IChatChannelsService chatChannelsService;
        private ServerPermissionsTestHelper permissions;
        private IServerEmojiService emojiService;
        private IServerStickerService stickerService;
        private ISaver<MediaFile> mediaFileSaver;

        public ChatMessageServiceTests(PostgresTestContainer postgressContainer)
        {
            var mediaServiceMock = new Mock<IMediaUrlService>();

            mediaServiceMock.Setup(
                x => x.GetDownloadUrlAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>()))
                .Returns((Guid id, string _, string _) => Task.FromResult(id.ToString() ?? null));
            mediaServiceMock.Setup(
                x => x.GetViewUrlAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>()))
                .Returns((Guid id, string _, string _) => Task.FromResult(id.ToString() ?? null));

            var builder = postgressContainer.RegisterTestPersistenceProvider();
            builder.RegisterInstance(mediaServiceMock.Object).As<IMediaUrlService>().SingleInstance();
            container = builder.Build();

            var testPersistenceProvider = container.Resolve<IPersistenceProvider>();
            Assert.Same(postgressContainer.postgreSQLProvider, testPersistenceProvider);

            clearTables = container.Resolve<ClearAllTables>();
            var defaultValues = container.Resolve<IEnumerable<IDefaultValues>>().OrderBy(x => x.Priority); ;

            foreach (var value in defaultValues)
            {
                value.InitAsync().Wait();
            }

            chatMessageService = container.Resolve<IChatMessageService>();
            chatServerService = container.Resolve<IChatServerService>();
            channelSaver = container.Resolve<ISaver<ChatChannel>>();
            userSaver = container.Resolve<ISaver<UserInfo>>();
            chatChannelsService = container.Resolve<IChatChannelsService>();
            permissions = new ServerPermissionsTestHelper(container);
            emojiService = container.Resolve<IServerEmojiService>();
            stickerService = container.Resolve<IServerStickerService>();
            mediaFileSaver = container.Resolve<ISaver<MediaFile>>();
        }
        public async ValueTask InitializeAsync()
        {
            await clearTables.ClearTablesAsync();
        }

        public async ValueTask DisposeAsync()
        {
            await clearTables.ClearTablesAsync();
            GC.SuppressFinalize(this);
        }

        [Fact]
        public async Task GetChatMessages_Empty()
        {
            var ct = TestContext.Current.CancellationToken;
            var (_, conversationId, owner, _) = await CreateServerWithChannelAndMemberAsync(ct);

            (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, owner.Id, ct: ct)).Items.Should().BeEmpty();
        }

        [Fact]
        public async Task GetChatMessages_NotExistingConversation_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var user = await permissions.CreateUserAsync(ct: ct);

            await FluentActions.Awaiting(() => chatMessageService.GetMessagesByConversationIdAsync(Guid.NewGuid(), user.Id, ct: ct))
                .Should().ThrowAsync<ValidationException>();
            await FluentActions.Awaiting(() => chatMessageService.GetMessagesByConversationIdAsync(Guid.Empty, user.Id, ct: ct))
                .Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task GetChatMessages_NotAMemberOfTheServer_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (_, conversationId, owner, _) = await CreateServerWithChannelAndMemberAsync(ct);
            var outsider = await permissions.CreateUserAsync(ct: ct);
            await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Content = "private" }, ct);

            await FluentActions.Awaiting(() => chatMessageService.GetMessagesByConversationIdAsync(conversationId, outsider.Id, ct: ct))
                .Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task GetChatMessages_MemberThatLeftTheServer_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, member) = await CreateServerWithChannelAndMemberAsync(ct);
            (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, member.Id, ct: ct)).Items.Should().BeEmpty();

            await using (var conn = await container.Resolve<IPersistenceProvider>().OpenConnectionAsync(ct))
            {
                await Dapper.SqlMapper.ExecuteAsync(conn, new Dapper.CommandDefinition(
                    """UPDATE "HootOut"."ServerMember" SET "Deleted" = TRUE WHERE "ChatServerId" = @ServerId AND "UserId" = @UserId""",
                    new { ServerId = server.Id, UserId = member.Id }, cancellationToken: ct));
            }

            await FluentActions.Awaiting(() => chatMessageService.GetMessagesByConversationIdAsync(conversationId, member.Id, ct: ct))
                .Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task GetChatMessages_One()
        {
            var ct = TestContext.Current.CancellationToken;
            Guid userId = Guid.NewGuid();
            Guid channelId = Guid.NewGuid();

            await userSaver.SaveAsync(new UserInfo
            {
                Id = userId,
                Username = "test123",
                Email = "test@test.com",
                Password = "123451"
            }, ct);

            var server = await chatServerService.CreateChatServerAsync(new CreateChatServerRequest
            {
                Name = "test123"
            }, userId, ct);

            var channel = new ChatChannel
            {
                Id = channelId,
                Name = "test",
                ChatServerId = server.Id,
            };

            await channelSaver.SaveAsync(channel, ct);

            string content = "This is a test message for a test case";

            await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest
            {
                ChatConversationId = channel.ChatConversationId,
                AuthorId = userId,
                Content = content
            }, ct);

            PageResult<ChatMessageDto> result = await chatMessageService.GetMessagesByConversationIdAsync(channel.ChatConversationId, userId, ct: ct);
            result.Items.Should().HaveCount(1);
            ChatMessageDto chatMessage = result.Items.Single();

            chatMessage.Id.Should().NotBeEmpty();
            chatMessage.ChatConversationId.Should().Be(channel.ChatConversationId);
            chatMessage.Author?.Id.Should().Be(userId);
            chatMessage.Author?.Username.Should().Be("test123");
            chatMessage.Content.Should().Be(content);
            chatMessage.CreatedAt.Should().NotBe(default);

            await FluentActions.Awaiting(() => chatMessageService.GetMessagesByConversationIdAsync(Guid.NewGuid(), userId, ct: ct))
                .Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task GetMessages_Many()
        {
            var ct = TestContext.Current.CancellationToken;
            Guid channelId = Guid.NewGuid();
            Guid channelId2 = Guid.NewGuid();
            Guid userId = Guid.NewGuid();
            Guid userId2 = Guid.NewGuid();

            await userSaver.SaveAsync(new UserInfo
            {
                Id = userId,
                Username = "test123",
                Email = "test@test.com",
                Password = "123451"
            }, ct);

            var username2 = "test321";
            await userSaver.SaveAsync(new UserInfo
            {
                Id = userId2,
                Username = "test321",
                Email = "test2@test.com",
                Password = "123451"
            }, ct);

            var server = await chatServerService.CreateChatServerAsync(new CreateChatServerRequest
            {
                Name = "test123"
            }, userId, ct);

            var invitation = await chatServerService.InviteMemberAsync(new InviteServerMemberRequest
            {
                ChatServerId = server.Id,
                Username = username2
            }, userId, ct);

            await chatServerService.UpdateServerInvitationAsync(new UpdateServerInvitationRequest
            {
                Id = invitation.Id,
                Status = Contracts.Common.Enums.InvitationStatus.Accepted
            }, userId2, ct);


            var channel1 = new ChatChannel
            {
                Id = channelId,
                Name = "test",
                ChatServerId = server.Id,
            };

            await channelSaver.SaveAsync(channel1, ct);

            var server2 = await chatServerService.CreateChatServerAsync(new CreateChatServerRequest
            {
                Name = "test123"
            }, userId2, ct);

            var channel2 = new ChatChannel
            {
                Id = channelId2,
                Name = "test",
                ChatServerId = server2.Id,
            };
            await channelSaver.SaveAsync(channel2, ct);

            await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = channel1.ChatConversationId, AuthorId = userId, Content = "test" }, ct);
            await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = channel1.ChatConversationId, AuthorId = userId, Content = "test" }, ct);
            await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = channel1.ChatConversationId, AuthorId = userId2, Content = "test" }, ct);
            await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = channel1.ChatConversationId, AuthorId = userId2, Content = "test" }, ct);

            await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = channel2.ChatConversationId, AuthorId = userId2, Content = "test" }, ct);
            await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = channel2.ChatConversationId, AuthorId = userId2, Content = "test" }, ct);
            await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = channel2.ChatConversationId, AuthorId = userId2, Content = "test" }, ct);

            (await chatMessageService.GetMessagesByConversationIdAsync(channel1.ChatConversationId, userId, ct: ct)).Items.Should().HaveCount(4);
            (await chatMessageService.GetMessagesByConversationIdAsync(channel1.ChatConversationId, userId2, ct: ct)).Items.Should().HaveCount(4);
            (await chatMessageService.GetMessagesByConversationIdAsync(channel2.ChatConversationId, userId2, ct: ct)).Items.Should().HaveCount(3);

            // userId is not a member of server2
            await FluentActions.Awaiting(() => chatMessageService.GetMessagesByConversationIdAsync(channel2.ChatConversationId, userId, ct: ct))
                .Should().ThrowAsync<ValidationException>();
        }
        #region Permissions

        [Fact]
        public async Task CreateMessage_NewMemberWithDefaultRole_CanSendMessages()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, member) = await CreateServerWithChannelAndMemberAsync(ct);

            var message = await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = member.Id, Content = "hello" }, ct);

            message.ChatConversationId.Should().Be(conversationId);
            (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, owner.Id, ct: ct)).Items.Select(x => x.Id).Should().Equal(message.Id);
        }

        [Fact]
        public async Task CreateMessage_MemberWithoutPermissions_ThrowsForbidden_AndNothingIsSaved()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, member) = await CreateServerWithChannelAndMemberAsync(ct);
            await permissions.RemoveAllPermissionsAsync(server.Id, owner.Id, member.Id, ct);
            (await permissions.GetUserPermissionsAsync(server.Id, member.Id, ct)).Should().BeEmpty();

            var act = () => chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = member.Id, Content = "hello" }, ct);

            (await act.Should().ThrowAsync<ForbiddenException>()).Which.RequiredPermission.Should().Be(ServerPermissionType.SendMessages);
            (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, owner.Id, ct: ct)).Items.Should().BeEmpty();
        }

        [Fact]
        public async Task ValidateReceive_MemberWithoutPermissions_CanStillReceiveMessages()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, member) = await CreateServerWithChannelAndMemberAsync(ct);
            await permissions.RemoveAllPermissionsAsync(server.Id, owner.Id, member.Id, ct);

            await FluentActions.Awaiting(() => chatMessageService.ValidateUserCanReceiveMessagesInConversationAsync(conversationId, member.Id, ct))
                .Should().NotThrowAsync();
            await FluentActions.Awaiting(() => chatMessageService.ValidateUserCanSendMessagesInConversationAsync(conversationId, member.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();

            // The messages of other members are still readable
            var message = await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Content = "for everyone" }, ct);
            (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, owner.Id, ct: ct)).Items.Select(x => x.Id).Should().Contain(message.Id);
        }

        [Fact]
        public async Task CreateMessage_MemberWithoutDefaultRoleButWithCustomSendMessagesRole_CanSendMessages()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, member) = await CreateServerWithChannelAndMemberAsync(ct);
            await permissions.RemoveAllPermissionsAsync(server.Id, owner.Id, member.Id, ct);
            await permissions.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, ServerPermissionType.SendMessages);

            await FluentActions.Awaiting(() => chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = member.Id, Content = "hello" }, ct))
                .Should().NotThrowAsync();
        }

        [Fact]
        public async Task CreateMessage_SendMessagesRemovedFromDefaultRole_DefaultMembersCannotSend_AdminCan()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, member) = await CreateServerWithChannelAndMemberAsync(ct);
            var defaultRole = await permissions.GetRoleByTypeAsync(server.Id, owner.Id, ServerRoleType.Default, ct);

            await permissions.PermissionsService.UpdateRolePermissionsAsync(
                new UpdateRolePermissionsRequest { RemovePermissions = [ServerPermissionType.SendMessages] }, server.Id, defaultRole.Id, owner.Id, ct);

            await FluentActions.Awaiting(() => chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = member.Id, Content = "member" }, ct))
                .Should().ThrowAsync<ForbiddenException>();
            await FluentActions.Awaiting(() => chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Content = "admin" }, ct))
                .Should().NotThrowAsync();
        }

        [Fact]
        public async Task CreateMessage_AdminRemovedFromDefaultRole_CanStillSend()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, _) = await CreateServerWithChannelAndMemberAsync(ct);
            await permissions.RemoveAllPermissionsAsync(server.Id, owner.Id, owner.Id, ct);

            await FluentActions.Awaiting(() => chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Content = "admin" }, ct))
                .Should().NotThrowAsync();
        }

        /// <summary>
        /// The member can send messages in server A, but it was removed from the Member role of server B:
        /// sending in A does not allow sending in B, although it can still receive the messages of B.
        /// </summary>
        [Fact]
        public async Task CreateMessage_SendMessagesInOtherServer_DoesNotApply()
        {
            var ct = TestContext.Current.CancellationToken;
            var (serverA, conversationA, ownerA, member) = await CreateServerWithChannelAndMemberAsync(ct);
            var ownerB = await permissions.CreateUserAsync(ct: ct);
            var serverB = await permissions.CreateServerAsync(ownerB.Id, "server B", ct);
            var channelB = await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "b", ChatServerId = serverB.Id }, ownerB.Id, ct);
            await permissions.JoinServerAsync(serverB.Id, ownerB.Id, member, ct);
            await permissions.RemoveAllPermissionsAsync(serverB.Id, ownerB.Id, member.Id, ct);

            await FluentActions.Awaiting(() => chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationA, AuthorId = member.Id, Content = "A" }, ct))
                .Should().NotThrowAsync();
            await FluentActions.Awaiting(() => chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = channelB.ChatConversationId, AuthorId = member.Id, Content = "B" }, ct))
                .Should().ThrowAsync<ForbiddenException>();
            await FluentActions.Awaiting(() => chatMessageService.ValidateUserCanReceiveMessagesInConversationAsync(channelB.ChatConversationId, member.Id, ct))
                .Should().NotThrowAsync();
        }

        [Fact]
        public async Task CreateMessage_NotAMemberOfTheServer_ThrowsValidation_EvenIfAdminInOtherServer()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, _) = await CreateServerWithChannelAndMemberAsync(ct);
            var outsider = await permissions.CreateUserAsync(ct: ct);
            await permissions.CreateServerAsync(outsider.Id, "own server", ct);

            await FluentActions.Awaiting(() => chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = outsider.Id, Content = "intruder" }, ct))
                .Should().ThrowAsync<ValidationException>();
            await FluentActions.Awaiting(() => chatMessageService.ValidateUserCanReceiveMessagesInConversationAsync(conversationId, outsider.Id, ct))
                .Should().ThrowAsync<ValidationException>();
            (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, owner.Id, ct: ct)).Items.Should().BeEmpty();
        }

        [Theory]
        [InlineData("😀")]
        [InlineData("hello 👋 😄")]
        [InlineData("👍🏽 👨‍👩‍👧‍👦 🏳️‍🌈")]
        [InlineData("🇪🇸 ❤️ 1️⃣ 日本語")]
        public async Task CreateMessage_WithUnicodeEmojis_SavedAndReadAsTheyAre(string content)
        {
            var ct = TestContext.Current.CancellationToken;
            var (_, conversationId, owner, member) = await CreateServerWithChannelAndMemberAsync(ct);

            var created = await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Content = content }, ct);
            created.Content.Should().Be(content);

            var read = (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, member.Id, ct: ct)).Items;
            read.Should().ContainSingle().Which.Content.Should().Be(content);
        }

        #region Custom emojis

        [Fact]
        public async Task CreateMessage_WithCustomEmojisOfTheServer_SavedAsTheyAreAndReturnedWithTheEmojis()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, member) = await CreateServerWithChannelAndMemberAsync(ct);
            var owl = await CreateEmojiAsync(server.Id, owner.Id, "owl", ct);
            var party = await CreateEmojiAsync(server.Id, owner.Id, "party", ct);
            var content = $"hi {CustomEmojiTokens.Format("owl", owl.Id)} {CustomEmojiTokens.Format("party", party.Id)}{CustomEmojiTokens.Format("owl", owl.Id)} 😀";

            // Any member can use them, not only the ones that manage emojis
            var created = await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = member.Id, Content = content }, ct);

            created.Content.Should().Be(content);
            created.CustomEmojis.Select(x => (x.Id, x.Name)).Should().BeEquivalentTo(new[] { (owl.Id, "owl"), (party.Id, "party") });
            created.CustomEmojis.Should().OnlyContain(x => !string.IsNullOrEmpty(x.Url));

            var read = (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, owner.Id, ct: ct)).Items.Should().ContainSingle().Subject;
            read.Content.Should().Be(content);
            read.CustomEmojis.Select(x => x.Id).Should().BeEquivalentTo(new[] { owl.Id, party.Id });
            read.CustomEmojis.Single(x => x.Id == owl.Id).Url.Should().Be(owl.Url);
        }

        [Fact]
        public async Task CreateMessage_WithoutCustomEmojis_HasEmptyList()
        {
            var ct = TestContext.Current.CancellationToken;
            var (_, conversationId, owner, _) = await CreateServerWithChannelAndMemberAsync(ct);

            // Text that looks like an emoji but is not a valid token is plain text
            const string content = ":owl: <:owl:not-a-guid> <:x:00000000-0000-0000-0000-000000000000x";
            var created = await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Content = content }, ct);

            created.CustomEmojis.Should().BeEmpty();
            (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, owner.Id, ct: ct)).Items
                .Should().ContainSingle().Which.CustomEmojis.Should().BeEmpty();
        }

        [Fact]
        public async Task CreateMessage_WithUnknownCustomEmoji_ThrowsValidationAndSavesNothing()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, _) = await CreateServerWithChannelAndMemberAsync(ct);
            var owl = await CreateEmojiAsync(server.Id, owner.Id, "owl", ct);
            var content = $"{CustomEmojiTokens.Format("owl", owl.Id)} {CustomEmojiTokens.Format("ghost", Guid.NewGuid())}";

            (await FluentActions.Awaiting(() => chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Content = content }, ct))
                .Should().ThrowAsync<ValidationException>())
                .Which.Errors.Should().ContainSingle(x => x.ErrorMessage == ChatMessageService.UnknownCustomEmojiMessage);

            (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, owner.Id, ct: ct)).Items.Should().BeEmpty();
        }

        [Fact]
        public async Task CreateMessage_WithCustomEmojiOfAnotherServer_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (_, conversationId, owner, _) = await CreateServerWithChannelAndMemberAsync(ct);
            // The author is the owner of the other server too: it is still not allowed here
            var otherServer = await permissions.CreateServerAsync(owner.Id, ct: ct);
            var foreign = await CreateEmojiAsync(otherServer.Id, owner.Id, "foreign", ct);

            (await FluentActions.Awaiting(() => chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Content = CustomEmojiTokens.Format("foreign", foreign.Id) }, ct))
                .Should().ThrowAsync<ValidationException>())
                .Which.Errors.Should().ContainSingle(x => x.ErrorMessage == ChatMessageService.UnknownCustomEmojiMessage);
        }

        [Fact]
        public async Task CreateMessage_WithDeletedCustomEmoji_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, _) = await CreateServerWithChannelAndMemberAsync(ct);
            var owl = await CreateEmojiAsync(server.Id, owner.Id, "owl", ct);
            await emojiService.DeleteServerEmojiAsync(server.Id, owl.Id, owner.Id, ct);

            await FluentActions.Awaiting(() => chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Content = CustomEmojiTokens.Format("owl", owl.Id) }, ct))
                .Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task GetMessages_CustomEmojiDeletedAfterwards_ReadWithoutIt()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, member) = await CreateServerWithChannelAndMemberAsync(ct);
            var owl = await CreateEmojiAsync(server.Id, owner.Id, "owl", ct);
            var party = await CreateEmojiAsync(server.Id, owner.Id, "party", ct);
            var content = $"{CustomEmojiTokens.Format("owl", owl.Id)} {CustomEmojiTokens.Format("party", party.Id)}";
            await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Content = content }, ct);

            await emojiService.DeleteServerEmojiAsync(server.Id, owl.Id, owner.Id, ct);

            // The content keeps the token: the client shows it as :owl: text
            var read = (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, member.Id, ct: ct)).Items.Should().ContainSingle().Subject;
            read.Content.Should().Be(content);
            read.CustomEmojis.Should().ContainSingle().Which.Id.Should().Be(party.Id);
        }

        [Fact]
        public async Task GetMessages_CustomEmojiRenamed_ReadWithTheNewName()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, _) = await CreateServerWithChannelAndMemberAsync(ct);
            var owl = await CreateEmojiAsync(server.Id, owner.Id, "owl", ct);
            var content = CustomEmojiTokens.Format("owl", owl.Id);
            await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Content = content }, ct);

            await emojiService.UpdateServerEmojiAsync(new UpdateServerEmojiRequest { Name = "big_owl" }, server.Id, owl.Id, owner.Id, ct);

            var read = (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, owner.Id, ct: ct)).Items.Should().ContainSingle().Subject;
            read.Content.Should().Be(content);
            read.CustomEmojis.Should().ContainSingle().Which.Name.Should().Be("big_owl");
        }

        [Fact]
        public async Task GetMessages_PageWithSeveralMessages_EachOneHasOnlyItsEmojis()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, _) = await CreateServerWithChannelAndMemberAsync(ct);
            var owl = await CreateEmojiAsync(server.Id, owner.Id, "owl", ct);
            var party = await CreateEmojiAsync(server.Id, owner.Id, "party", ct);
            var contents = new[]
            {
                CustomEmojiTokens.Format("owl", owl.Id),
                "no emojis",
                CustomEmojiTokens.Format("party", party.Id),
            };
            foreach (var content in contents)
            {
                await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Content = content }, ct);
            }

            var read = (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, owner.Id, ct: ct)).Items.ToDictionary(x => x.Content ?? "");
            read[contents[0]].CustomEmojis.Select(x => x.Id).Should().Equal(owl.Id);
            read[contents[1]].CustomEmojis.Should().BeEmpty();
            read[contents[2]].CustomEmojis.Select(x => x.Id).Should().Equal(party.Id);
        }

        private async Task<HootOut.Contracts.ServerEmojis.Dtos.ServerEmojiDto> CreateEmojiAsync(Guid serverId, Guid userId, string name, CancellationToken ct)
        {
            var mediaFile = Persistable.CreateNew<MediaFile>();
            mediaFile.FileName = $"emoji-{mediaFile.Id}.png";
            mediaFile.Checksum = Guid.NewGuid().ToString("N");
            mediaFile.ContentType = "image/png";
            mediaFile.BytesSize = 1024;
            mediaFile.Url = $"http://localhost/media/{mediaFile.Id}";
            mediaFile.OwnerId = userId;
            await mediaFileSaver.SaveAsync(mediaFile, ct);

            return await emojiService.CreateServerEmojiAsync(new CreateServerEmojiRequest { Name = name, MediaFileId = mediaFile.Id }, serverId, userId, ct);
        }

        #endregion

        #region Stickers

        [Fact]
        public async Task CreateMessage_WithStickerOfTheServer_SavedAndReturnedWithTheSticker()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, member) = await CreateServerWithChannelAndMemberAsync(ct);
            var sticker = await CreateStickerAsync(server.Id, owner.Id, "Happy owl", ct);

            // Any member can send them, not only the ones that manage stickers
            var created = await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = member.Id, Type = ChatMessageType.Sticker, StickerId = sticker.Id }, ct);

            created.Content.Should().BeEmpty();
            created.Type.Should().Be(ChatMessageType.Sticker);
            created.Sticker.Should().BeEquivalentTo(new MessageStickerDto { Id = sticker.Id, Name = "Happy owl", Url = sticker.Url });
            created.Attachments.Should().BeEmpty();

            var read = (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, owner.Id, ct: ct)).Items.Should().ContainSingle().Subject;
            read.Id.Should().Be(created.Id);
            read.Content.Should().BeEmpty();
            read.Type.Should().Be(ChatMessageType.Sticker);
            read.Sticker.Should().BeEquivalentTo(created.Sticker);
        }

        [Fact]
        public async Task CreateMessage_WithoutSticker_HasNoSticker()
        {
            var ct = TestContext.Current.CancellationToken;
            var (_, conversationId, owner, _) = await CreateServerWithChannelAndMemberAsync(ct);

            var created = await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Content = "hoot" }, ct);

            created.Type.Should().Be(ChatMessageType.Text);
            created.Sticker.Should().BeNull();
            var read = (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, owner.Id, ct: ct)).Items.Should().ContainSingle().Subject;
            read.Type.Should().Be(ChatMessageType.Text);
            read.Sticker.Should().BeNull();
        }

        [Fact]
        public async Task CreateMessage_StickerWithTextOrAttachments_ThrowsValidationAndSavesNothing()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, _) = await CreateServerWithChannelAndMemberAsync(ct);
            var sticker = await CreateStickerAsync(server.Id, owner.Id, "owl", ct);
            var file = await CreateMediaFileAsync(owner.Id, ct);

            (await FluentActions.Awaiting(() => chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Type = ChatMessageType.Sticker, StickerId = sticker.Id, Content = "hi" }, ct))
                .Should().ThrowAsync<ValidationException>())
                .Which.Errors.Should().ContainSingle(x => x.ErrorMessage == CreateChatMessageRequestValidator.StickerAloneMessage);
            (await FluentActions.Awaiting(() => chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest
            {
                ChatConversationId = conversationId,
                AuthorId = owner.Id,
                Type = ChatMessageType.Sticker,
                StickerId = sticker.Id,
                Attachments = [new CreateChatAttachmentRequest { MediaFileId = file.Id }]
            }, ct))
                .Should().ThrowAsync<ValidationException>())
                .Which.Errors.Should().ContainSingle(x => x.ErrorMessage == CreateChatMessageRequestValidator.StickerAloneMessage);

            (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, owner.Id, ct: ct)).Items.Should().BeEmpty();
        }

        [Fact]
        public async Task CreateMessage_StickerWithOnlySpaces_IsSentWithoutText()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, _) = await CreateServerWithChannelAndMemberAsync(ct);
            var sticker = await CreateStickerAsync(server.Id, owner.Id, "owl", ct);

            var created = await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Type = ChatMessageType.Sticker, StickerId = sticker.Id, Content = "  " }, ct);

            created.Sticker!.Id.Should().Be(sticker.Id);
        }

        [Fact]
        public async Task CreateMessage_EmptyStickerId_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (_, conversationId, owner, _) = await CreateServerWithChannelAndMemberAsync(ct);

            await FluentActions.Awaiting(() => chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Type = ChatMessageType.Sticker, StickerId = Guid.Empty }, ct))
                .Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task CreateMessage_StickerTypeWithoutSticker_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (_, conversationId, owner, _) = await CreateServerWithChannelAndMemberAsync(ct);

            (await FluentActions.Awaiting(() => chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Type = ChatMessageType.Sticker }, ct))
                .Should().ThrowAsync<ValidationException>())
                .Which.Errors.Should().Contain(x => x.ErrorMessage == CreateChatMessageRequestValidator.StickerRequiredMessage);
        }

        [Fact]
        public async Task CreateMessage_TextTypeWithSticker_ThrowsValidationAndSavesNothing()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, _) = await CreateServerWithChannelAndMemberAsync(ct);
            var sticker = await CreateStickerAsync(server.Id, owner.Id, "owl", ct);

            // Without Type the message is text: the sticker is not ignored, the request is wrong
            (await FluentActions.Awaiting(() => chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Content = "hi", StickerId = sticker.Id }, ct))
                .Should().ThrowAsync<ValidationException>())
                .Which.Errors.Should().ContainSingle(x => x.ErrorMessage == CreateChatMessageRequestValidator.StickerOnlyInStickerMessages);

            (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, owner.Id, ct: ct)).Items.Should().BeEmpty();
        }

        [Fact]
        public async Task CreateMessage_UnknownType_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (_, conversationId, owner, _) = await CreateServerWithChannelAndMemberAsync(ct);

            await FluentActions.Awaiting(() => chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Type = (ChatMessageType)30, Content = "/poll" }, ct))
                .Should().ThrowAsync<ValidationException>();
            (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, owner.Id, ct: ct)).Items.Should().BeEmpty();
        }

        [Fact]
        public async Task CreateMessage_WithUnknownSticker_ThrowsValidationAndSavesNothing()
        {
            var ct = TestContext.Current.CancellationToken;
            var (_, conversationId, owner, _) = await CreateServerWithChannelAndMemberAsync(ct);

            (await FluentActions.Awaiting(() => chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Type = ChatMessageType.Sticker, StickerId = Guid.NewGuid() }, ct))
                .Should().ThrowAsync<ValidationException>())
                .Which.Errors.Should().ContainSingle(x => x.ErrorMessage == ChatMessageService.UnknownStickerMessage);

            (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, owner.Id, ct: ct)).Items.Should().BeEmpty();
        }

        [Fact]
        public async Task CreateMessage_WithStickerOfAnotherServer_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (_, conversationId, owner, _) = await CreateServerWithChannelAndMemberAsync(ct);
            // The author is the owner of the other server too: it is still not allowed here
            var otherServer = await permissions.CreateServerAsync(owner.Id, ct: ct);
            var foreign = await CreateStickerAsync(otherServer.Id, owner.Id, "foreign", ct);

            (await FluentActions.Awaiting(() => chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Type = ChatMessageType.Sticker, StickerId = foreign.Id }, ct))
                .Should().ThrowAsync<ValidationException>())
                .Which.Errors.Should().ContainSingle(x => x.ErrorMessage == ChatMessageService.UnknownStickerMessage);
        }

        [Fact]
        public async Task CreateMessage_WithDeletedSticker_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, _) = await CreateServerWithChannelAndMemberAsync(ct);
            var sticker = await CreateStickerAsync(server.Id, owner.Id, "owl", ct);
            await stickerService.DeleteServerStickerAsync(server.Id, sticker.Id, owner.Id, ct);

            (await FluentActions.Awaiting(() => chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Type = ChatMessageType.Sticker, StickerId = sticker.Id }, ct))
                .Should().ThrowAsync<ValidationException>())
                .Which.Errors.Should().ContainSingle(x => x.ErrorMessage == ChatMessageService.UnknownStickerMessage);
        }

        [Fact]
        public async Task CreateMessage_StickerFromMemberWithoutSendMessages_ThrowsForbidden()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, member) = await CreateServerWithChannelAndMemberAsync(ct);
            var sticker = await CreateStickerAsync(server.Id, owner.Id, "owl", ct);
            await permissions.RemoveAllPermissionsAsync(server.Id, owner.Id, member.Id, ct);

            await FluentActions.Awaiting(() => chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = member.Id, Type = ChatMessageType.Sticker, StickerId = sticker.Id }, ct))
                .Should().ThrowAsync<ForbiddenException>();
            (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, owner.Id, ct: ct)).Items.Should().BeEmpty();
        }

        [Fact]
        public async Task GetMessages_StickerDeletedAfterwards_ReadAsStickerButWithoutTheSticker()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, member) = await CreateServerWithChannelAndMemberAsync(ct);
            var sticker = await CreateStickerAsync(server.Id, owner.Id, "owl", ct);
            await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Type = ChatMessageType.Sticker, StickerId = sticker.Id }, ct);

            await stickerService.DeleteServerStickerAsync(server.Id, sticker.Id, owner.Id, ct);

            // The client knows it was a sticker and shows that it was deleted
            var read = (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, member.Id, ct: ct)).Items.Should().ContainSingle().Subject;
            read.Type.Should().Be(ChatMessageType.Sticker);
            read.Sticker.Should().BeNull();
        }

        [Fact]
        public async Task GetMessages_StickerRenamed_ReadWithTheNewName()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, _) = await CreateServerWithChannelAndMemberAsync(ct);
            var sticker = await CreateStickerAsync(server.Id, owner.Id, "owl", ct);
            await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Type = ChatMessageType.Sticker, StickerId = sticker.Id }, ct);

            await stickerService.UpdateServerStickerAsync(new UpdateServerStickerRequest { Name = "Big owl" }, server.Id, sticker.Id, owner.Id, ct);

            (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, owner.Id, ct: ct)).Items
                .Should().ContainSingle().Which.Sticker!.Name.Should().Be("Big owl");
        }

        [Fact]
        public async Task GetMessages_PageWithSeveralMessages_EachOneHasItsSticker()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, conversationId, owner, _) = await CreateServerWithChannelAndMemberAsync(ct);
            var owl = await CreateStickerAsync(server.Id, owner.Id, "owl", ct);
            var party = await CreateStickerAsync(server.Id, owner.Id, "party", ct);
            var first = await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Type = ChatMessageType.Sticker, StickerId = owl.Id }, ct);
            var text = await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Content = "no sticker" }, ct);
            var second = await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Type = ChatMessageType.Sticker, StickerId = party.Id }, ct);
            var again = await chatMessageService.CreateChatMessageAsync(new CreateChatMessageRequest { ChatConversationId = conversationId, AuthorId = owner.Id, Type = ChatMessageType.Sticker, StickerId = owl.Id }, ct);

            var read = (await chatMessageService.GetMessagesByConversationIdAsync(conversationId, owner.Id, ct: ct)).Items.ToDictionary(x => x.Id);
            read[first.Id].Sticker!.Id.Should().Be(owl.Id);
            read[text.Id].Type.Should().Be(ChatMessageType.Text);
            read[text.Id].Sticker.Should().BeNull();
            read[second.Id].Sticker!.Id.Should().Be(party.Id);
            read[again.Id].Sticker!.Id.Should().Be(owl.Id);
        }

        private async Task<MediaFile> CreateMediaFileAsync(Guid userId, CancellationToken ct)
        {
            var mediaFile = Persistable.CreateNew<MediaFile>();
            mediaFile.FileName = $"sticker-{mediaFile.Id}.png";
            mediaFile.Checksum = Guid.NewGuid().ToString("N");
            mediaFile.ContentType = "image/png";
            mediaFile.BytesSize = 1024;
            mediaFile.Url = $"http://localhost/media/{mediaFile.Id}";
            mediaFile.OwnerId = userId;
            await mediaFileSaver.SaveAsync(mediaFile, ct);
            return mediaFile;
        }

        private async Task<ServerStickerDto> CreateStickerAsync(Guid serverId, Guid userId, string name, CancellationToken ct)
        {
            var mediaFile = await CreateMediaFileAsync(userId, ct);
            return await stickerService.CreateServerStickerAsync(new CreateServerStickerRequest { Name = name, MediaFileId = mediaFile.Id }, serverId, userId, ct);
        }

        #endregion

        private async Task<(ChatServerDto server, Guid conversationId, UserDto owner, UserDto member)> CreateServerWithChannelAndMemberAsync(CancellationToken ct)
        {
            var owner = await permissions.CreateUserAsync(ct: ct);
            var member = await permissions.CreateUserAsync(ct: ct);
            var server = await permissions.CreateServerAsync(owner.Id, ct: ct);
            var channel = await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "general", ChatServerId = server.Id }, owner.Id, ct);
            await permissions.JoinServerAsync(server.Id, owner.Id, member, ct);
            return (server, channel.ChatConversationId, owner, member);
        }

        #endregion
    }
}
