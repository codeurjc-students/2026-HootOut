using Autofac;
using FluentAssertions;
using HootOut.CommonDomain.DefaultValues;
using HootOut.CommonDomain.Persistence;
using HootOut.CommonIntegrationTests.PostgreSQL;
using HootOut.Contracts.ChatChannels.Dtos;
using HootOut.Contracts.ChatChannels.Requests;
using HootOut.Contracts.ChatMessage.Dtos;
using HootOut.Contracts.ChatMessage.Requests;
using HootOut.Contracts.ChatMessage.Services;
using HootOut.Contracts.Common;
using HootOut.HootOutAPI.IntegrationTests.Common;
using System.Net;
using System.Net.Http.Json;

namespace HootOut.HootOutAPI.IntegrationTests.Controllers
{
    /// <summary>
    /// GET /api/v1/chatchannels/getByServerId and GET /api/v1/chatmessages: only members of the server
    /// (with or without permissions) can list the channels and read the messages.
    /// </summary>
    [Collection("IntegrationTests")]
    public class ConversationAccessControllerTests : PermissionsControllerTestBase, IClassFixture<APIFixture>, IAsyncLifetime
    {
        private readonly ILifetimeScope container;
        private readonly ClearAllTables clearTables;

        public ConversationAccessControllerTests(APIFixture apiFixture)
        {
            httpClient = apiFixture.CreateHttpsClient();
            container = apiFixture.AutofacRoot.BeginLifetimeScope();

            var testPersistenceProvider = container.Resolve<IPersistenceProvider>();
            Assert.Same(apiFixture.PostgreSQLProvider, testPersistenceProvider);

            clearTables = container.Resolve<ClearAllTables>();
            var defaultValues = container.Resolve<IEnumerable<IDefaultValues>>().OrderBy(x => x.Priority);

            foreach (var value in defaultValues)
            {
                value.InitAsync().Wait();
            }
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
        public async Task Outsider_CannotListChannelsNorReadMessages()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var outsider = await CreateApiUserAsync("outsider-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            var channel = await CreateChannelWithMessageAsync(owner, server.Id, "secret message", ct);

            (await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ChannelsUrl}/getByServerId?serverId={server.Id}", outsider.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest);

            var response = await SendAuthorizeHttpRequest(HttpMethod.Get, $"/api/v1/chatmessages?chatConversationId={channel.ChatConversationId}", outsider.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await response.Content.ReadAsStringAsync(ct)).Should().NotContain("secret message");
        }

        [Fact]
        public async Task OwnerOfOtherServer_CannotReadThisServer()
        {
            var ct = TestContext.Current.CancellationToken;
            var ownerA = await CreateApiUserAsync("owner-a-user", ct);
            var ownerB = await CreateApiUserAsync("owner-b-user", ct);
            await CreateApiServerAsync(ownerA, "server-a", ct);
            var serverB = await CreateApiServerAsync(ownerB, "server-b", ct);
            var channelB = await CreateChannelWithMessageAsync(ownerB, serverB.Id, "only for B", ct);

            (await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ChannelsUrl}/getByServerId?serverId={serverB.Id}", ownerA.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await SendAuthorizeHttpRequest(HttpMethod.Get, $"/api/v1/chatmessages?chatConversationId={channelB.ChatConversationId}", ownerA.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        /// <summary>Permissions are not needed to read: a member without any permission still sees channels and messages.</summary>
        [Fact]
        public async Task MemberWithoutPermissions_CanListChannelsAndReadMessages()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var member = await CreateApiUserAsync("member-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            var channel = await CreateChannelWithMessageAsync(owner, server.Id, "hello members", ct);
            await JoinApiServerAsync(owner, member, server.Id, ct);
            await RemoveAllPermissionsAsync(owner, server.Id, member.Id, ct);

            var response = await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ChannelsUrl}/getByServerId?serverId={server.Id}", member.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            (await response.Content.ReadFromJsonAsync<List<ChatChannelDto>>(ct))!.Select(x => x.Id).Should().Equal(channel.Id);

            response = await SendAuthorizeHttpRequest(HttpMethod.Get, $"/api/v1/chatmessages?chatConversationId={channel.ChatConversationId}", member.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            (await response.Content.ReadFromJsonAsync<PageResult<ChatMessageDto>>(ct))!.Items.Select(x => x.Content).Should().Equal("hello members");
        }

        [Fact]
        public async Task WithoutToken_ReturnsUnauthorized()
        {
            var ct = TestContext.Current.CancellationToken;

            (await httpClient!.GetAsync($"{ChannelsUrl}/getByServerId?serverId={Guid.NewGuid()}", ct)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await httpClient!.GetAsync($"/api/v1/chatmessages?chatConversationId={Guid.NewGuid()}", ct)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        private async Task<ChatChannelDto> CreateChannelWithMessageAsync(ApiUser owner, Guid serverId, string content, CancellationToken ct)
        {
            var response = await SendAuthorizeHttpRequest(HttpMethod.Post, ChannelsUrl, new CreateChatChannelRequest { Name = "general", ChatServerId = serverId }, owner.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var channel = (await response.Content.ReadFromJsonAsync<ChatChannelDto>(ct))!;

            // Messages are sent through WebSockets, so the service is used directly here
            await container.Resolve<IChatMessageService>().CreateChatMessageAsync(new CreateChatMessageRequest
            {
                ChatConversationId = channel.ChatConversationId,
                AuthorId = owner.Id,
                Content = content
            }, ct);

            return channel;
        }
    }
}
