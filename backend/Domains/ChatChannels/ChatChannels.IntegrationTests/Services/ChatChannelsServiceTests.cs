using Autofac;
using FluentAssertions;
using HootOut.ChatChannels.Repositories;
using HootOut.ChatServers.Entities;
using HootOut.CommonDomain.DefaultValues;
using HootOut.CommonDomain.Persistence;
using HootOut.CommonIntegrationTests.PostgreSQL;
using HootOut.CommonIntegrationTests.S3;
using HootOut.Contracts.ChatChannels.Dtos;
using HootOut.Contracts.ChatChannels.Requests;
using HootOut.Contracts.ChatChannels.Services;
using HootOut.Contracts.Common.Saver;
using HootOut.Users.Entities;

namespace HootOut.ChatChannels.IntegrationTests.Services
{
    [Collection("IntegrationTests")]
    public class ChatChannelsServiceTests : IClassFixture<PostgresTestContainer>, IClassFixture<TestS3Container>, IAsyncLifetime
    {
        private IContainer container;
        private ClearAllTables clearTables;

        private IChatChannelsService chatChannelsService;
        private ISaver<ChatServer> serverSaver;
        private ISaver<UserInfo> userSaver;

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
            serverSaver = container.Resolve<ISaver<ChatServer>>();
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
            (await chatChannelsService.GetChannelsByServerIdAsync(Guid.NewGuid(), ct)).Should().BeEmpty();
        }

        [Fact]
        public async Task GetChatChannelsByServerId_One()
        {
            var ct = TestContext.Current.CancellationToken;
            string name = "nameTest";
            Guid serverId = Guid.NewGuid();
            var user = await CreateUserAsync(ct);

            await serverSaver.SaveAsync(new ChatServer
            {
                Id = serverId,
                OwnerId = user.Id,
                Name = "test",
            }, ct);

            await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest
            {
                Name = name,
                ChatServerId = serverId
            }, user.Id, ct);

            IEnumerable<ChatChannelDto> result = await chatChannelsService.GetChannelsByServerIdAsync(serverId, ct);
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

            Guid serverId = Guid.NewGuid();

            await serverSaver.SaveAsync(new ChatServer
            {
                Id = serverId,
                OwnerId = user.Id,
                Name = "test",
            }, ct);

            var serverId2 = Guid.NewGuid();
            await serverSaver.SaveAsync(new ChatServer
            {
                Id = serverId2,
                OwnerId = user.Id,
                Name = "other test server",
            }, ct);

            await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "1", ChatServerId = serverId }, user.Id, ct);
            await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "2", ChatServerId = serverId }, user.Id, ct);
            await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "1", ChatServerId = serverId }, user.Id, ct);
            await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "1", ChatServerId = serverId2 }, user.Id, ct);

            (await chatChannelsService.GetChannelsByServerIdAsync(serverId, ct)).Should().HaveCount(3);
        }

        [Fact]
        public async Task UpdateChannel_Ok()
        {
            var ct = TestContext.Current.CancellationToken;
            Guid serverId = Guid.NewGuid();

            var user = await CreateUserAsync(ct);

            await serverSaver.SaveAsync(new ChatServer
            {
                Id = serverId,
                OwnerId = user.Id,
                Name = "test",
            }, ct);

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
            Guid serverId = Guid.NewGuid();

            await serverSaver.SaveAsync(new ChatServer
            {
                Id = serverId,
                OwnerId = user.Id,
                Name = "test",
            }, ct);

            var newChannel = await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "test", ChatServerId = serverId }, user.Id, ct);

            IChatChannelRepository search = container.Resolve<IChatChannelRepository>();
            var channel = await search.GetChannelByIdAsync(newChannel.Id, ct);

            var id = await chatChannelsService.DeleteChatChannelAsync(channel!.Id, user.Id, ct);
            id.Should().Be(channel.Id);

            var deletedChannel = await search.GetChannelByIdAsync(id, ct);
            deletedChannel.Should().BeNull();

            var channels = await chatChannelsService.GetChannelsByServerIdAsync(serverId, ct);
            channels.Should().NotBeNull();
            channels.Should().BeEmpty();
        }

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
