using Autofac;
using FluentAssertions;
using HootOut.CommonDomain.DefaultValues;
using HootOut.CommonDomain.Persistence;
using HootOut.CommonIntegrationTests.PostgreSQL;
using HootOut.Contracts.ChatServers.Dtos;
using HootOut.Contracts.Common;
using HootOut.Contracts.Permissions.Enums;
using HootOut.HootOutAPI.IntegrationTests.Common;
using System.Net;
using System.Net.Http.Json;

namespace HootOut.HootOutAPI.IntegrationTests.Controllers
{
    /// <summary>
    /// DELETE /api/v1/chatservers/{serverId}/members/{memberId}: kick a member out of the server.
    /// </summary>
    [Collection("IntegrationTests")]
    public class ChatServersControllerKickTests : PermissionsControllerTestBase, IClassFixture<APIFixture>, IAsyncLifetime
    {
        private readonly ILifetimeScope container;
        private readonly ClearAllTables clearTables;

        public ChatServersControllerKickTests(APIFixture apiFixture)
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
        public async Task Owner_KicksMember_ReturnsOk_AndMemberLosesAccess()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var member = await CreateApiUserAsync("member-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await JoinApiServerAsync(owner, member, server.Id, ct);
            var memberId = await GetServerMemberIdAsync(owner, server.Id, member.Id, ct);

            (await KickRequestAsync(owner, server.Id, memberId, ct)).StatusCode.Should().Be(HttpStatusCode.OK);

            (await GetMemberUserIdsAsync(owner, server.Id, ct)).Should().Equal(owner.Id);

            // The server disappears from the member's list and its endpoints answer as to an outsider
            var joined = await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ServersUrl}/joined", member.AccessToken, ct);
            joined.StatusCode.Should().Be(HttpStatusCode.OK);
            (await joined.Content.ReadFromJsonAsync<PageResult<ChatServerDto>>(ct))!.Items.Should().BeEmpty();
            (await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ServersUrl}/{server.Id}", member.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ServersUrl}/{server.Id}/members", member.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ChannelsUrl}/getByServerId?serverId={server.Id}", member.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task KickedMember_CanBeInvitedAgain_WithTheDefaultPermissions()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var member = await CreateApiUserAsync("member-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await JoinApiServerAsync(owner, member, server.Id, ct);
            await GrantPermissionsAsync(owner, server.Id, member.Id, ct, ServerPermissionType.CreateChannels);
            var memberId = await GetServerMemberIdAsync(owner, server.Id, member.Id, ct);

            (await KickRequestAsync(owner, server.Id, memberId, ct)).StatusCode.Should().Be(HttpStatusCode.OK);
            await JoinApiServerAsync(owner, member, server.Id, ct);

            (await GetServerMemberIdAsync(owner, server.Id, member.Id, ct)).Should().NotBe(memberId);
            (await GetMyPermissionsAsync(member, server.Id, ct)).Should().BeEquivalentTo(new[] { ServerPermissionType.SendMessages });
        }

        [Fact]
        public async Task MemberWithoutKickMembers_ReturnsForbidden()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var member = await CreateApiUserAsync("member-user", ct);
            var target = await CreateApiUserAsync("target-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await JoinApiServerAsync(owner, member, server.Id, ct);
            await JoinApiServerAsync(owner, target, server.Id, ct);
            var targetId = await GetServerMemberIdAsync(owner, server.Id, target.Id, ct);

            (await KickRequestAsync(member, server.Id, targetId, ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

            (await GetMemberUserIdsAsync(owner, server.Id, ct)).Should().Contain(target.Id);
        }

        [Fact]
        public async Task MemberWithKickMembers_KicksMember_ButNotAnAdmin()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var moderator = await CreateApiUserAsync("moderator-user", ct);
            var target = await CreateApiUserAsync("target-user", ct);
            var admin = await CreateApiUserAsync("admin-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await JoinApiServerAsync(owner, moderator, server.Id, ct);
            await JoinApiServerAsync(owner, target, server.Id, ct);
            await JoinApiServerAsync(owner, admin, server.Id, ct);
            await GrantPermissionsAsync(owner, server.Id, moderator.Id, ct, ServerPermissionType.KickMembers);
            var adminRole = (await GetRolesAsync(owner, server.Id, ct)).Single(x => x.Type == ServerRoleType.Admin);
            var adminMemberId = await GetServerMemberIdAsync(owner, server.Id, admin.Id, ct);
            (await AddMemberToRoleRequestAsync(owner, server.Id, adminRole.Id, adminMemberId, ct)).StatusCode.Should().Be(HttpStatusCode.OK);
            var targetId = await GetServerMemberIdAsync(owner, server.Id, target.Id, ct);

            (await KickRequestAsync(moderator, server.Id, adminMemberId, ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await KickRequestAsync(moderator, server.Id, targetId, ct)).StatusCode.Should().Be(HttpStatusCode.OK);

            var members = await GetMemberUserIdsAsync(owner, server.Id, ct);
            members.Should().Contain(admin.Id);
            members.Should().NotContain(target.Id);
        }

        [Fact]
        public async Task KickTheOwner_ReturnsBadRequest()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var admin = await CreateApiUserAsync("admin-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await JoinApiServerAsync(owner, admin, server.Id, ct);
            var adminRole = (await GetRolesAsync(owner, server.Id, ct)).Single(x => x.Type == ServerRoleType.Admin);
            var adminMemberId = await GetServerMemberIdAsync(owner, server.Id, admin.Id, ct);
            (await AddMemberToRoleRequestAsync(owner, server.Id, adminRole.Id, adminMemberId, ct)).StatusCode.Should().Be(HttpStatusCode.OK);
            var ownerMemberId = await GetServerMemberIdAsync(owner, server.Id, owner.Id, ct);

            (await KickRequestAsync(admin, server.Id, ownerMemberId, ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await KickRequestAsync(owner, server.Id, ownerMemberId, ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

            (await GetMemberUserIdsAsync(owner, server.Id, ct)).Should().Contain(owner.Id);
        }

        [Fact]
        public async Task MemberOfAnotherServer_ReturnsBadRequest()
        {
            var ct = TestContext.Current.CancellationToken;
            var ownerA = await CreateApiUserAsync("owner-a-user", ct);
            var ownerB = await CreateApiUserAsync("owner-b-user", ct);
            var memberB = await CreateApiUserAsync("member-b-user", ct);
            var serverA = await CreateApiServerAsync(ownerA, "server-a", ct);
            var serverB = await CreateApiServerAsync(ownerB, "server-b", ct);
            await JoinApiServerAsync(ownerB, memberB, serverB.Id, ct);
            var memberBId = await GetServerMemberIdAsync(ownerB, serverB.Id, memberB.Id, ct);

            // With the id of server A (where ownerA is Admin) and with the id of server B (where ownerA is an outsider)
            (await KickRequestAsync(ownerA, serverA.Id, memberBId, ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await KickRequestAsync(ownerA, serverB.Id, memberBId, ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

            (await GetMemberUserIdsAsync(ownerB, serverB.Id, ct)).Should().Contain(memberB.Id);
        }

        [Fact]
        public async Task UnknownMember_ReturnsBadRequest()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);

            (await KickRequestAsync(owner, server.Id, Guid.NewGuid(), ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task InvalidIds_ReturnNotFound()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);

            (await SendAuthorizeHttpRequest(HttpMethod.Delete, $"{ServersUrl}/not-a-guid/members/{Guid.NewGuid()}", owner.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await SendAuthorizeHttpRequest(HttpMethod.Delete, $"{ServersUrl}/{Guid.NewGuid()}/members/not-a-guid", owner.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        [Fact]
        public async Task WithoutToken_ReturnsUnauthorized()
        {
            var ct = TestContext.Current.CancellationToken;

            (await httpClient!.DeleteAsync($"{ServersUrl}/{Guid.NewGuid()}/members/{Guid.NewGuid()}", ct))
                .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        private Task<HttpResponseMessage> KickRequestAsync(ApiUser user, Guid serverId, Guid memberId, CancellationToken ct)
            => SendAuthorizeHttpRequest(HttpMethod.Delete, $"{ServersUrl}/{serverId}/members/{memberId}", user.AccessToken, ct);

        private async Task<List<Guid>> GetMemberUserIdsAsync(ApiUser requester, Guid serverId, CancellationToken ct)
        {
            var response = await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ServersUrl}/{serverId}/members?pageSize=50", requester.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return (await response.Content.ReadFromJsonAsync<PageResult<ServerMemberDto>>(ct))!.Items.Select(x => x.UserId).ToList();
        }
    }
}
