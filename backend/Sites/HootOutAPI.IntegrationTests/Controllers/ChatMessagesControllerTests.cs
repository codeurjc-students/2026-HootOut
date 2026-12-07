using Autofac;
using FluentAssertions;
using HootOut.CommonDomain.DefaultValues;
using HootOut.CommonDomain.Persistence;
using HootOut.CommonIntegrationTests.PostgreSQL;
using HootOut.Contracts.Authentication.Responses;
using HootOut.Contracts.ChatChannels.Requests;
using HootOut.Contracts.ChatChannels.Services;
using HootOut.Contracts.ChatMessage.Dtos;
using HootOut.Contracts.ChatMessage.Requests;
using HootOut.Contracts.ChatMessage.Services;
using HootOut.Contracts.ChatServers.Requests;
using HootOut.Contracts.ChatServers.Services;
using HootOut.Contracts.Common;
using HootOut.HootOutAPI.IntegrationTests.Common;
using System.Net;
using System.Net.Http.Json;

namespace HootOut.HootOutAPI.IntegrationTests.Controllers
{
    [Collection("IntegrationTests")]
    public class ChatMessagesControllerTests : TestControllerBase, IClassFixture<APIFixture>, IDisposable, IAsyncLifetime
    {
        private readonly ILifetimeScope container;
        private readonly ClearAllTables clearTables;

        public ChatMessagesControllerTests(APIFixture apiFixture)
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
        public async Task GetMessagesById_ReturnsOk_Empty()
        {
            var ct = TestContext.Current.CancellationToken;
            await RegisterAsync(ct);

            var loginResponse = await LoginAsync(DefaultEmail, DefaultPassword, ct);
            var auth = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>(ct);

            Guid chatConversationId = Guid.NewGuid();
            var response = await SendAuthorizeHttpRequest(
                HttpMethod.Get,
                $"/api/v1/chatMessages?chatConversationId={chatConversationId.ToString()}",
                auth?.AccessToken!,
                ct
            );

            response.StatusCode.Should().Be(HttpStatusCode.OK);

            var messages = await response.Content.ReadFromJsonAsync<PageResult<ChatMessageDto>>(ct);
            messages.Should().NotBeNull();
            messages.Items.Should().BeEmpty();
        }

        [Fact]
        public async Task GetMessagesById_ReturnsOk_One()
        {
            var ct = TestContext.Current.CancellationToken;
            await RegisterAsync(ct);

            var loginResponse = await LoginAsync(DefaultEmail, DefaultPassword, ct);
            var auth = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>(ct);

            Guid authorId = GetUserIdFromAccessToken(auth?.AccessToken);

            IChatServerService serverService = container.Resolve<IChatServerService>();
            var server = await serverService.CreateChatServerAsync(new CreateChatServerRequest
            {
                Name = "test123"
            }, authorId, ct);


            IChatChannelsService channelService = container.Resolve<IChatChannelsService>();
            var channel = await channelService.CreateChatChannelAsync(new CreateChatChannelRequest
            {
                ChatServerId = server.Id,
                Name = "test123"
            },authorId,  ct);

            string content = "test1";

            IChatMessageService chatMessageService = container.Resolve<IChatMessageService>();
            await chatMessageService.CreateChatMessageAsync(
                new CreateChatMessageRequest
                {
                    ChatConversationId = channel.ChatConversationId,
                    AuthorId = authorId,
                    Content = content
                }, ct);

            var server2 = await serverService.CreateChatServerAsync(new CreateChatServerRequest
            {
                Name = "test123"
            }, authorId, ct);

            var channel2 = await channelService.CreateChatChannelAsync(new CreateChatChannelRequest
            {
                ChatServerId = server2.Id,
                Name = "test123"
            }, authorId, ct);

            // store another message so there are more messages
            await chatMessageService.CreateChatMessageAsync(
                new CreateChatMessageRequest
                {
                    ChatConversationId = channel2.ChatConversationId,
                    AuthorId = authorId,
                    Content = content
                }, ct);

            var response = await SendAuthorizeHttpRequest(
                HttpMethod.Get,
                $"/api/v1/chatMessages?chatConversationId={channel.ChatConversationId.ToString()}",
                auth?.AccessToken!,
                ct
            );

            response.StatusCode.Should().Be(HttpStatusCode.OK);

            var result = await response.Content.ReadFromJsonAsync<PageResult<ChatMessageDto>>(ct);
            result.Should().NotBeNull();

            var messages = result.Items;
            messages.Should().NotBeNullOrEmpty();
            messages.Count().Should().Be(1);

            var message = messages.Single();
            message.Id.Should().NotBeEmpty();
            message.Author.Should().NotBeNull();
            message.Author.Id.Should().Be(authorId);
            message.ChatConversationId.Should().Be(channel.ChatConversationId);
            message.Content.Should().Be(content);

            response = await SendAuthorizeHttpRequest(
                HttpMethod.Get,
                $"/api/v1/chatMessages?chatConversationId={Guid.NewGuid().ToString()}",
                auth?.AccessToken!,
                ct
            );

            response.StatusCode.Should().Be(HttpStatusCode.OK);

            result = await response.Content.ReadFromJsonAsync<PageResult<ChatMessageDto>>(ct);
            result.Should().NotBeNull();

            messages = result.Items;
            messages.Should().NotBeNull();
            messages.Should().BeEmpty();
        } 

        public void Dispose()
        {
            container.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
