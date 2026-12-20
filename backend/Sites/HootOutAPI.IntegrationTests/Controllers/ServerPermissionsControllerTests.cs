using Autofac;
using FluentAssertions;
using HootOut.CommonDomain.DefaultValues;
using HootOut.CommonDomain.Persistence;
using HootOut.CommonIntegrationTests.PostgreSQL;
using HootOut.Contracts.ChatChannels.Dtos;
using HootOut.Contracts.ChatChannels.Requests;
using HootOut.Contracts.ChatServers.Requests;
using HootOut.Contracts.Permissions.Enums;
using HootOut.HootOutAPI.IntegrationTests.Common;
using System.Net;
using System.Net.Http.Json;

namespace HootOut.HootOutAPI.IntegrationTests.Controllers
{
    /// <summary>
    /// Permissions applied to the endpoints of channels and invitations (403 Forbidden when the permission is missing).
    /// </summary>
    [Collection("IntegrationTests")]
    public class ServerPermissionsControllerTests : PermissionsControllerTestBase, IClassFixture<APIFixture>, IAsyncLifetime
    {
        private readonly ILifetimeScope container;
        private readonly ClearAllTables clearTables;

        public ServerPermissionsControllerTests(APIFixture apiFixture)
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

        public static TheoryData<ServerPermissionType?> ChannelAndInvitationPermissions =>
        [
            null!,
            ServerPermissionType.CreateChannels,
            ServerPermissionType.UpdateChannels,
            ServerPermissionType.DeleteChannels,
            ServerPermissionType.AddMembers,
        ];

        /// <summary>
        /// The member only has <paramref name="granted"/> (or nothing but SendMessages when it is null):
        /// it can only use the endpoint of that permission, the others answer 403.
        /// </summary>
        [Theory]
        [MemberData(nameof(ChannelAndInvitationPermissions))]
        public async Task ChannelAndInvitationEndpoints_OnlyTheGrantedOneReturnsOk(ServerPermissionType? granted)
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var member = await CreateApiUserAsync("member-user", ct);
            var invited = await CreateApiUserAsync("invited-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await JoinApiServerAsync(owner, member, server.Id, ct);
            if (granted.HasValue)
            {
                await GrantPermissionsAsync(owner, server.Id, member.Id, ct, granted.Value);
            }
            var toUpdate = await CreateChannelAsync(owner, server.Id, "to-update", ct);
            var toDelete = await CreateChannelAsync(owner, server.Id, "to-delete", ct);

            var create = await SendAuthorizeHttpRequest(HttpMethod.Post, $"/api/v1/chatservers/{server.Id}/channels", new CreateChatChannelRequest { Name = "created" }, member.AccessToken, ct);
            var update = await SendAuthorizeHttpRequest(HttpMethod.Put, $"{ChannelsUrl}/{toUpdate.Id}", new UpdateChatChannelRequest { Name = "updated" }, member.AccessToken, ct);
            var delete = await SendAuthorizeHttpRequest(HttpMethod.Delete, $"{ChannelsUrl}/{toDelete.Id}", member.AccessToken, ct);
            var invite = await SendAuthorizeHttpRequest(HttpMethod.Post, $"/api/v1/chatservers/{server.Id}/invitations", new InviteServerMemberRequest { Username = invited.Username }, member.AccessToken, ct);

            create.StatusCode.Should().Be(granted == ServerPermissionType.CreateChannels ? HttpStatusCode.OK : HttpStatusCode.Forbidden);
            update.StatusCode.Should().Be(granted == ServerPermissionType.UpdateChannels ? HttpStatusCode.OK : HttpStatusCode.Forbidden);
            delete.StatusCode.Should().Be(granted == ServerPermissionType.DeleteChannels ? HttpStatusCode.OK : HttpStatusCode.Forbidden);
            invite.StatusCode.Should().Be(granted == ServerPermissionType.AddMembers ? HttpStatusCode.OK : HttpStatusCode.Forbidden);

            // Forbidden requests did not change anything
            var channels = await GetChannelsAsync(owner, server.Id, ct);
            channels.Any(x => x.Name == "created").Should().Be(granted == ServerPermissionType.CreateChannels);
            channels.Single(x => x.Id == toUpdate.Id).Name.Should().Be(granted == ServerPermissionType.UpdateChannels ? "updated" : "to-update");
            channels.Any(x => x.Id == toDelete.Id).Should().Be(granted != ServerPermissionType.DeleteChannels);
        }

        [Fact]
        public async Task Owner_CanUseEveryChannelAndInvitationEndpoint()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var invited = await CreateApiUserAsync("invited-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);

            var channel = await CreateChannelAsync(owner, server.Id, "general", ct);
            (await SendAuthorizeHttpRequest(HttpMethod.Put, $"{ChannelsUrl}/{channel.Id}", new UpdateChatChannelRequest { Name = "renamed" }, owner.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.OK);
            (await SendAuthorizeHttpRequest(HttpMethod.Delete, $"{ChannelsUrl}/{channel.Id}", owner.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.OK);
            (await SendAuthorizeHttpRequest(HttpMethod.Post, $"/api/v1/chatservers/{server.Id}/invitations", new InviteServerMemberRequest { Username = invited.Username }, owner.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task ChannelPermissionInOtherServer_ReturnsForbiddenInThisServer()
        {
            var ct = TestContext.Current.CancellationToken;
            var ownerA = await CreateApiUserAsync("owner-a-user", ct);
            var ownerB = await CreateApiUserAsync("owner-b-user", ct);
            var member = await CreateApiUserAsync("member-user", ct);
            var serverA = await CreateApiServerAsync(ownerA, "server-a", ct);
            var serverB = await CreateApiServerAsync(ownerB, "server-b", ct);
            await JoinApiServerAsync(ownerA, member, serverA.Id, ct);
            await JoinApiServerAsync(ownerB, member, serverB.Id, ct);
            await GrantPermissionsAsync(ownerA, serverA.Id, member.Id, ct, ServerPermissionType.CreateChannels, ServerPermissionType.AddMembers);

            (await SendAuthorizeHttpRequest(HttpMethod.Post, $"/api/v1/chatservers/{serverA.Id}/channels", new CreateChatChannelRequest { Name = "a" }, member.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.OK);
            (await SendAuthorizeHttpRequest(HttpMethod.Post, $"/api/v1/chatservers/{serverB.Id}/channels", new CreateChatChannelRequest { Name = "b" }, member.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.Forbidden);

            (await GetMyPermissionsAsync(member, serverA.Id, ct)).Should().BeEquivalentTo(new[] { ServerPermissionType.SendMessages, ServerPermissionType.CreateChannels, ServerPermissionType.AddMembers });
            (await GetMyPermissionsAsync(member, serverB.Id, ct)).Should().BeEquivalentTo(new[] { ServerPermissionType.SendMessages });
        }

        [Fact]
        public async Task OwnerOfOtherServer_CannotManageChannelsOfThisServer()
        {
            var ct = TestContext.Current.CancellationToken;
            var ownerA = await CreateApiUserAsync("owner-a-user", ct);
            var ownerB = await CreateApiUserAsync("owner-b-user", ct);
            await CreateApiServerAsync(ownerA, "server-a", ct);
            var serverB = await CreateApiServerAsync(ownerB, "server-b", ct);
            await JoinApiServerAsync(ownerB, ownerA, serverB.Id, ct);
            var channelB = await CreateChannelAsync(ownerB, serverB.Id, "general", ct);

            (await SendAuthorizeHttpRequest(HttpMethod.Post, $"/api/v1/chatservers/{serverB.Id}/channels", new CreateChatChannelRequest { Name = "x" }, ownerA.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await SendAuthorizeHttpRequest(HttpMethod.Put, $"{ChannelsUrl}/{channelB.Id}", new UpdateChatChannelRequest { Name = "hacked" }, ownerA.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await SendAuthorizeHttpRequest(HttpMethod.Delete, $"{ChannelsUrl}/{channelB.Id}", ownerA.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task UserNotInTheServer_ChannelEndpoints_ReturnsForbidden()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var outsider = await CreateApiUserAsync("outsider-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            var channel = await CreateChannelAsync(owner, server.Id, "general", ct);

            (await SendAuthorizeHttpRequest(HttpMethod.Post, $"/api/v1/chatservers/{server.Id}/channels", new CreateChatChannelRequest { Name = "x" }, outsider.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await SendAuthorizeHttpRequest(HttpMethod.Put, $"{ChannelsUrl}/{channel.Id}", new UpdateChatChannelRequest { Name = "hacked" }, outsider.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await SendAuthorizeHttpRequest(HttpMethod.Delete, $"{ChannelsUrl}/{channel.Id}", outsider.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task PermissionRemovedFromRole_EndpointReturnsForbiddenAgain()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var member = await CreateApiUserAsync("member-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await JoinApiServerAsync(owner, member, server.Id, ct);
            var role = await GrantPermissionsAsync(owner, server.Id, member.Id, ct, ServerPermissionType.CreateChannels);

            (await SendAuthorizeHttpRequest(HttpMethod.Post, $"/api/v1/chatservers/{server.Id}/channels", new CreateChatChannelRequest { Name = "first" }, member.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.OK);

            (await UpdateRolePermissionsRequestAsync(owner, server.Id, role.Id, [], [ServerPermissionType.CreateChannels], ct)).StatusCode.Should().Be(HttpStatusCode.OK);

            (await SendAuthorizeHttpRequest(HttpMethod.Post, $"/api/v1/chatservers/{server.Id}/channels", new CreateChatChannelRequest { Name = "second" }, member.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        private async Task<ChatChannelDto> CreateChannelAsync(ApiUser user, Guid serverId, string name, CancellationToken ct)
        {
            var response = await SendAuthorizeHttpRequest(HttpMethod.Post, $"/api/v1/chatservers/{serverId}/channels", new CreateChatChannelRequest { Name = name }, user.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return (await response.Content.ReadFromJsonAsync<ChatChannelDto>(ct))!;
        }

        private async Task<List<ChatChannelDto>> GetChannelsAsync(ApiUser user, Guid serverId, CancellationToken ct)
        {
            var response = await SendAuthorizeHttpRequest(HttpMethod.Get, $"/api/v1/chatservers/{serverId}/channels", user.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return (await response.Content.ReadFromJsonAsync<List<ChatChannelDto>>(ct))!;
        }
    }
}
