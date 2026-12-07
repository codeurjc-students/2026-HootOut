using Autofac;
using FluentAssertions;
using HootOut.ChatChannels.Repositories;
using HootOut.CommonDomain.DefaultValues;
using HootOut.CommonDomain.Persistence;
using HootOut.CommonIntegrationTests.Permissions;
using HootOut.CommonIntegrationTests.PostgreSQL;
using HootOut.CommonIntegrationTests.S3;
using HootOut.Contracts.ChatChannels.Dtos;
using HootOut.Contracts.ChatChannels.Requests;
using HootOut.Contracts.ChatChannels.Services;
using HootOut.Contracts.ChatServers.Dtos;
using HootOut.Contracts.Common.Exceptions;
using HootOut.Contracts.Common.Saver;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Contracts.Permissions.Requests;
using HootOut.Contracts.Users.Dtos;
using HootOut.Users.Entities;

namespace HootOut.ChatChannels.IntegrationTests.Services
{
    [Collection("IntegrationTests")]
    public class ChatChannelsServiceTests : IClassFixture<PostgresTestContainer>, IClassFixture<TestS3Container>, IAsyncLifetime
    {
        private IContainer container;
        private ClearAllTables clearTables;

        private IChatChannelsService chatChannelsService;
        private ISaver<UserInfo> userSaver;
        private ServerPermissionsTestHelper permissions;

        public ChatChannelsServiceTests(PostgresTestContainer postgresContainer)
        {
            var builder = postgresContainer.RegisterTestPersistenceProvider();
            container = builder.Build();

            var testPersistenceProvider = container.Resolve<IPersistenceProvider>();
            Assert.Same(postgresContainer.postgreSQLProvider, testPersistenceProvider);

            clearTables = container.Resolve<ClearAllTables>();
            var defaultValues = container.Resolve<IEnumerable<IDefaultValues>>().OrderBy(x => x.Priority); ;

            foreach (var value in defaultValues)
            {
                value.InitAsync().Wait();
            }

            chatChannelsService = container.Resolve<IChatChannelsService>();
            permissions = new ServerPermissionsTestHelper(container);
            userSaver = container.Resolve<ISaver<UserInfo>>();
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
        public async Task GetChatChannelsByServerId_Empty()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await permissions.CreateUserAsync(ct: ct);
            var server = await permissions.CreateServerAsync(owner.Id, ct: ct);

            (await chatChannelsService.GetChannelsByServerIdAsync(server.Id, owner.Id, ct)).Should().BeEmpty();
        }

        [Fact]
        public async Task GetChatChannelsByServerId_NotAMember_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await permissions.CreateUserAsync(ct: ct);
            var outsider = await permissions.CreateUserAsync(ct: ct);
            var server = await permissions.CreateServerAsync(owner.Id, ct: ct);
            await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "secret", ChatServerId = server.Id }, owner.Id, ct);

            await FluentActions.Awaiting(() => chatChannelsService.GetChannelsByServerIdAsync(server.Id, outsider.Id, ct))
                .Should().ThrowAsync<FluentValidation.ValidationException>();
            await FluentActions.Awaiting(() => chatChannelsService.GetChannelsByServerIdAsync(Guid.NewGuid(), owner.Id, ct))
                .Should().ThrowAsync<FluentValidation.ValidationException>();
        }

        [Fact]
        public async Task GetChatChannelsByServerId_MemberWithoutPermissions_CanSeeTheChannels()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var channel = await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "general", ChatServerId = server.Id }, owner.Id, ct);
            await permissions.RemoveAllPermissionsAsync(server.Id, owner.Id, member.Id, ct);

            (await chatChannelsService.GetChannelsByServerIdAsync(server.Id, member.Id, ct)).Select(x => x.Id).Should().Equal(channel.Id);
        }

        [Fact]
        public async Task GetChatChannelsByServerId_One()
        {
            var ct = TestContext.Current.CancellationToken;
            string name = "nameTest";
            var user = await CreateUserAsync(ct);

            var serverId = (await permissions.CreateServerAsync(user.Id, "test server", ct)).Id;

            await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest
            {
                Name = name,
                ChatServerId = serverId
            }, user.Id, ct);

            IEnumerable<ChatChannelDto> result = await chatChannelsService.GetChannelsByServerIdAsync(serverId, user.Id, ct);
            result.Should().HaveCount(1);
            ChatChannelDto chatChannel = result.Single();

            chatChannel.Id.Should().NotBeEmpty();
            chatChannel.ChatServerId.Should().Be(serverId);
            chatChannel.Name.Should().Be(name);
            chatChannel.CreatedAt.Should().NotBe(default);
            chatChannel.ModifiedAt.Should().NotBe(default);
        }

        [Fact]
        public async Task GetChatChannelsByServerId_Many()
        {
            var ct = TestContext.Current.CancellationToken;

            var user = await CreateUserAsync(ct);

            var serverId = (await permissions.CreateServerAsync(user.Id, "test server", ct)).Id;
            var serverId2 = (await permissions.CreateServerAsync(user.Id, "other test server", ct)).Id;

            await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "1", ChatServerId = serverId }, user.Id, ct);
            await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "2", ChatServerId = serverId }, user.Id, ct);
            await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "1", ChatServerId = serverId }, user.Id, ct);
            await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "1", ChatServerId = serverId2 }, user.Id, ct);

            (await chatChannelsService.GetChannelsByServerIdAsync(serverId, user.Id, ct)).Should().HaveCount(3);
        }

        [Fact]
        public async Task UpdateChannel_Ok()
        {
            var ct = TestContext.Current.CancellationToken;

            var user = await CreateUserAsync(ct);

            var serverId = (await permissions.CreateServerAsync(user.Id, "test server", ct)).Id;

            var newChannel = await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "test", ChatServerId = serverId }, user.Id, ct);

            IChatChannelRepository search = container.Resolve<IChatChannelRepository>();
            var channel = await search.GetChannelByIdAsync(newChannel.Id, ct);

            channel.Should().NotBeNull();
            channel.Id.Should().Be(newChannel.Id);
            channel.ChatServerId.Should().Be(newChannel.ChatServerId);
            channel.Name.Should().Be(newChannel.Name);

            var newName = "New Name";
            var updatedChannel = await chatChannelsService.UpdateChatChannelAsync(new UpdateChatChannelRequest { Id = channel.Id, Name = newName }, user.Id, ct);
            updatedChannel.Should().NotBeNull();
            updatedChannel.Name.Should().Be(newName);

            channel = await search.GetChannelByIdAsync(newChannel.Id, ct);
            channel.Should().NotBeNull();
            channel.Name.Should().Be(newName);
        }

        [Fact]
        public async Task DeleteChannel_Ok()
        {
            var ct = TestContext.Current.CancellationToken;
            var user = await CreateUserAsync(ct);

            var serverId = (await permissions.CreateServerAsync(user.Id, "test server", ct)).Id;

            var newChannel = await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "test", ChatServerId = serverId }, user.Id, ct);

            IChatChannelRepository search = container.Resolve<IChatChannelRepository>();
            var channel = await search.GetChannelByIdAsync(newChannel.Id, ct);

            var id = await chatChannelsService.DeleteChatChannelAsync(channel!.Id, user.Id, ct);
            id.Should().Be(channel.Id);

            var deletedChannel = await search.GetChannelByIdAsync(id, ct);
            deletedChannel.Should().BeNull();

            var channels = await chatChannelsService.GetChannelsByServerIdAsync(serverId, user.Id, ct);
            channels.Should().NotBeNull();
            channels.Should().BeEmpty();
        }

        #region Permissions

        [Fact]
        public async Task ServerOwner_IsAdmin_CanCreateUpdateAndDeleteChannels()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await permissions.CreateUserAsync(ct: ct);
            var server = await permissions.CreateServerAsync(owner.Id, ct: ct);

            var channel = await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "c", ChatServerId = server.Id }, owner.Id, ct);
            (await chatChannelsService.UpdateChatChannelAsync(new UpdateChatChannelRequest { Id = channel.Id, Name = "renamed" }, owner.Id, ct)).Name.Should().Be("renamed");
            (await chatChannelsService.DeleteChatChannelAsync(channel.Id, owner.Id, ct)).Should().Be(channel.Id);
        }

        [Fact]
        public async Task CreateChannel_DefaultMember_ThrowsForbidden_AndNothingIsSaved()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);

            var act = () => chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "c", ChatServerId = server.Id }, member.Id, ct);

            (await act.Should().ThrowAsync<ForbiddenException>()).Which.RequiredPermission.Should().Be(ServerPermissionType.CreateChannels);
            (await chatChannelsService.GetChannelsByServerIdAsync(server.Id, owner.Id, ct)).Should().BeEmpty();
        }

        [Fact]
        public async Task CreateChannel_MemberWithCreateChannels_Ok()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            await permissions.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, ServerPermissionType.CreateChannels);

            var channel = await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "c", ChatServerId = server.Id }, member.Id, ct);

            channel.ChatServerId.Should().Be(server.Id);
            (await chatChannelsService.GetChannelsByServerIdAsync(server.Id, owner.Id, ct)).Select(x => x.Id).Should().Equal(channel.Id);
        }

        [Fact]
        public async Task UpdateChannel_DefaultMember_ThrowsForbidden_AndNameIsNotChanged()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var channel = await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "c", ChatServerId = server.Id }, owner.Id, ct);

            var act = () => chatChannelsService.UpdateChatChannelAsync(new UpdateChatChannelRequest { Id = channel.Id, Name = "hacked" }, member.Id, ct);

            (await act.Should().ThrowAsync<ForbiddenException>()).Which.RequiredPermission.Should().Be(ServerPermissionType.UpdateChannels);
            (await container.Resolve<IChatChannelRepository>().GetChannelByIdAsync(channel.Id, ct))!.Name.Should().Be("c");
        }

        [Fact]
        public async Task UpdateChannel_MemberWithUpdateChannels_Ok()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var channel = await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "c", ChatServerId = server.Id }, owner.Id, ct);
            await permissions.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, ServerPermissionType.UpdateChannels);

            var updated = await chatChannelsService.UpdateChatChannelAsync(new UpdateChatChannelRequest { Id = channel.Id, Name = "new name" }, member.Id, ct);

            updated.Name.Should().Be("new name");
            (await container.Resolve<IChatChannelRepository>().GetChannelByIdAsync(channel.Id, ct))!.Name.Should().Be("new name");
        }

        [Fact]
        public async Task DeleteChannel_DefaultMember_ThrowsForbidden_AndChannelIsKept()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var channel = await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "c", ChatServerId = server.Id }, owner.Id, ct);

            var act = () => chatChannelsService.DeleteChatChannelAsync(channel.Id, member.Id, ct);

            (await act.Should().ThrowAsync<ForbiddenException>()).Which.RequiredPermission.Should().Be(ServerPermissionType.DeleteChannels);
            (await container.Resolve<IChatChannelRepository>().GetChannelByIdAsync(channel.Id, ct)).Should().NotBeNull();
        }

        [Fact]
        public async Task DeleteChannel_MemberWithDeleteChannels_Ok()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var channel = await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "c", ChatServerId = server.Id }, owner.Id, ct);
            await permissions.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, ServerPermissionType.DeleteChannels);

            (await chatChannelsService.DeleteChatChannelAsync(channel.Id, member.Id, ct)).Should().Be(channel.Id);
            (await container.Resolve<IChatChannelRepository>().GetChannelByIdAsync(channel.Id, ct)).Should().BeNull();
        }

        public static TheoryData<ServerPermissionType> ChannelPermissions =>
        [
            ServerPermissionType.CreateChannels,
            ServerPermissionType.UpdateChannels,
            ServerPermissionType.DeleteChannels,
        ];

        /// <summary>Each channel permission only allows its own action, never the other two.</summary>
        [Theory]
        [MemberData(nameof(ChannelPermissions))]
        public async Task ChannelPermission_OnlyAllowsItsOwnAction(ServerPermissionType granted)
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var channel = await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "c", ChatServerId = server.Id }, owner.Id, ct);
            await permissions.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, granted);

            var create = () => chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "other", ChatServerId = server.Id }, member.Id, ct);
            var update = () => chatChannelsService.UpdateChatChannelAsync(new UpdateChatChannelRequest { Id = channel.Id, Name = "renamed" }, member.Id, ct);
            var delete = () => chatChannelsService.DeleteChatChannelAsync(channel.Id, member.Id, ct);

            if (granted == ServerPermissionType.CreateChannels) await create.Should().NotThrowAsync();
            else await create.Should().ThrowAsync<ForbiddenException>();

            if (granted == ServerPermissionType.UpdateChannels) await update.Should().NotThrowAsync();
            else await update.Should().ThrowAsync<ForbiddenException>();

            if (granted == ServerPermissionType.DeleteChannels) await delete.Should().NotThrowAsync();
            else await delete.Should().ThrowAsync<ForbiddenException>();
        }

        [Fact]
        public async Task ChannelActions_UserNotInTheServer_ThrowsForbidden()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await permissions.CreateUserAsync(ct: ct);
            var outsider = await permissions.CreateUserAsync(ct: ct);
            var server = await permissions.CreateServerAsync(owner.Id, ct: ct);
            var channel = await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "c", ChatServerId = server.Id }, owner.Id, ct);

            await FluentActions.Awaiting(() => chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "x", ChatServerId = server.Id }, outsider.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();
            await FluentActions.Awaiting(() => chatChannelsService.UpdateChatChannelAsync(new UpdateChatChannelRequest { Id = channel.Id, Name = "hacked" }, outsider.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();
            await FluentActions.Awaiting(() => chatChannelsService.DeleteChatChannelAsync(channel.Id, outsider.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();
        }

        /// <summary>
        /// The user is the owner (Admin) of server A and has every channel permission there,
        /// but it is only a default member of server B: none of its permissions applies to B.
        /// </summary>
        [Fact]
        public async Task ChannelPermissions_AreNotSharedBetweenServers()
        {
            var ct = TestContext.Current.CancellationToken;
            var userA = await permissions.CreateUserAsync(ct: ct);
            var ownerB = await permissions.CreateUserAsync(ct: ct);
            var serverA = await permissions.CreateServerAsync(userA.Id, "server A", ct);
            var serverB = await permissions.CreateServerAsync(ownerB.Id, "server B", ct);
            await permissions.JoinServerAsync(serverB.Id, ownerB.Id, userA, ct);
            var channelB = await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "b", ChatServerId = serverB.Id }, ownerB.Id, ct);

            // Admin in A
            await FluentActions.Awaiting(() => chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "a", ChatServerId = serverA.Id }, userA.Id, ct))
                .Should().NotThrowAsync();

            // Nothing in B
            await FluentActions.Awaiting(() => chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "x", ChatServerId = serverB.Id }, userA.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();
            await FluentActions.Awaiting(() => chatChannelsService.UpdateChatChannelAsync(new UpdateChatChannelRequest { Id = channelB.Id, Name = "hacked" }, userA.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();
            await FluentActions.Awaiting(() => chatChannelsService.DeleteChatChannelAsync(channelB.Id, userA.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();
        }

        [Fact]
        public async Task ChannelPermission_CustomRoleInOtherServer_DoesNotApply()
        {
            var ct = TestContext.Current.CancellationToken;
            var ownerA = await permissions.CreateUserAsync(ct: ct);
            var ownerB = await permissions.CreateUserAsync(ct: ct);
            var member = await permissions.CreateUserAsync(ct: ct);
            var serverA = await permissions.CreateServerAsync(ownerA.Id, "server A", ct);
            var serverB = await permissions.CreateServerAsync(ownerB.Id, "server B", ct);
            await permissions.JoinServerAsync(serverA.Id, ownerA.Id, member, ct);
            await permissions.JoinServerAsync(serverB.Id, ownerB.Id, member, ct);
            await permissions.GrantPermissionsAsync(serverA.Id, ownerA.Id, member.Id, ct, ServerPermissionType.CreateChannels);

            await FluentActions.Awaiting(() => chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "a", ChatServerId = serverA.Id }, member.Id, ct))
                .Should().NotThrowAsync();
            await FluentActions.Awaiting(() => chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "b", ChatServerId = serverB.Id }, member.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();
        }

        [Fact]
        public async Task ChannelPermission_RemovedFromRole_IsLost()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var role = await permissions.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, ServerPermissionType.CreateChannels);
            await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "c", ChatServerId = server.Id }, member.Id, ct);

            await permissions.PermissionsService.UpdateRolePermissionsAsync(
                new UpdateRolePermissionsRequest { RemovePermissions = [ServerPermissionType.CreateChannels] }, server.Id, role.Id, owner.Id, ct);

            await FluentActions.Awaiting(() => chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "c2", ChatServerId = server.Id }, member.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();
        }

        [Fact]
        public async Task ChannelPermission_MemberRemovedFromRole_IsLost()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var role = await permissions.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, ServerPermissionType.CreateChannels);

            var memberId = await permissions.GetServerMemberIdAsync(server.Id, member.Id, ct);
            await permissions.PermissionsService.RemoveMemberFromRoleAsync(server.Id, role.Id, memberId, owner.Id, ct);

            await FluentActions.Awaiting(() => chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "c", ChatServerId = server.Id }, member.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();
        }

        [Fact]
        public async Task ChannelPermission_RoleDeleted_IsLost()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var role = await permissions.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, ServerPermissionType.CreateChannels);

            await permissions.PermissionsService.DeleteServerRoleAsync(server.Id, role.Id, owner.Id, ct);

            await FluentActions.Awaiting(() => chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "c", ChatServerId = server.Id }, member.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();
        }

        private async Task<(ChatServerDto server, UserDto owner, UserDto member)> CreateServerWithMemberAsync(CancellationToken ct)
        {
            var owner = await permissions.CreateUserAsync(ct: ct);
            var member = await permissions.CreateUserAsync(ct: ct);
            var server = await permissions.CreateServerAsync(owner.Id, ct: ct);
            await permissions.JoinServerAsync(server.Id, owner.Id, member, ct);
            return (server, owner, member);
        }

        #endregion


        private async Task<UserInfo> CreateUserAsync(CancellationToken ct)
        {
            var user = Persistable.CreateNew<UserInfo>();
            user.Username = $"User-{user.Id}";
            user.Email = $"{user.Id}@hootout.com";
            user.Password = "12345";
            await userSaver.SaveAsync(user, ct);
            return user;
        }
    }
}
