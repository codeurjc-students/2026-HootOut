using Autofac;
using FluentAssertions;
using HootOut.CommonDomain.DefaultValues;
using HootOut.CommonDomain.Persistence;
using HootOut.CommonIntegrationTests.PostgreSQL;
using HootOut.Contracts.ChatServers.Dtos;
using HootOut.Contracts.Common;
using HootOut.Contracts.Permissions.Dtos;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Contracts.Permissions.Requests;
using HootOut.HootOutAPI.IntegrationTests.Common;
using System.Net;
using System.Net.Http.Json;

namespace HootOut.HootOutAPI.IntegrationTests.Controllers
{
    /// <summary>
    /// /api/v1/serverrole: roles, role permissions and role members of a server, with the status codes the frontend receives.
    /// </summary>
    [Collection("IntegrationTests")]
    public class ServerRoleControllerTests : PermissionsControllerTestBase, IClassFixture<APIFixture>, IAsyncLifetime
    {
        private readonly ILifetimeScope container;
        private readonly ClearAllTables clearTables;

        public ServerRoleControllerTests(APIFixture apiFixture)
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
        public async Task AnyEndpoint_WithoutToken_ReturnsUnauthorized()
        {
            var ct = TestContext.Current.CancellationToken;
            var serverId = Guid.NewGuid();
            var roleId = Guid.NewGuid();

            (await httpClient!.GetAsync($"{ServerRoleUrl}/{serverId}/roles", ct)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await httpClient!.GetAsync($"{ServerRoleUrl}/{serverId}/permissions", ct)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await httpClient!.PostAsJsonAsync($"{ServerRoleUrl}/{serverId}/role/", new CreateRoleRequest { Name = "x" }, ct)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await httpClient!.DeleteAsync($"{ServerRoleUrl}/{serverId}/role/{roleId}", ct)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task Owner_FullRoleLifecycle_ReturnsOk()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var member = await CreateApiUserAsync("member-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await JoinApiServerAsync(owner, member, server.Id, ct);
            var memberId = await GetServerMemberIdAsync(owner, server.Id, member.Id, ct);

            // Create
            var response = await CreateRoleRequestAsync(owner, server.Id, "Moderators", ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var role = (await response.Content.ReadFromJsonAsync<ServerRoleDto>(ct))!;
            role.Type.Should().Be(ServerRoleType.Custom);
            role.ChatServerId.Should().Be(server.Id);

            // List and get
            (await GetRolesAsync(owner, server.Id, ct)).Select(x => x.Type).Should().BeEquivalentTo(new[] { ServerRoleType.Admin, ServerRoleType.Default, ServerRoleType.Custom });
            response = await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ServerRoleUrl}/{server.Id}/role/{role.Id}", owner.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            (await response.Content.ReadFromJsonAsync<ServerRoleDto>(ct))!.Name.Should().Be("Moderators");

            // Rename
            response = await SendAuthorizeHttpRequest(HttpMethod.Put, $"{ServerRoleUrl}/{server.Id}/role/{role.Id}", new UpdateRoleRequest { Name = "Mods" }, owner.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            (await response.Content.ReadFromJsonAsync<ServerRoleDto>(ct))!.Name.Should().Be("Mods");

            // Permissions
            response = await UpdateRolePermissionsRequestAsync(owner, server.Id, role.Id, [ServerPermissionType.CreateChannels, ServerPermissionType.AddMembers], [], ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response = await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ServerRoleUrl}/{server.Id}/role/{role.Id}/permissions", owner.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            (await response.Content.ReadFromJsonAsync<List<ServerPermissionType>>(ct)).Should()
                .BeEquivalentTo(new[] { ServerPermissionType.CreateChannels, ServerPermissionType.AddMembers });

            // Members
            response = await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ServerRoleUrl}/{server.Id}/role/{role.Id}/nonMembers", owner.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            (await response.Content.ReadFromJsonAsync<PageResult<ServerMemberDto>>(ct))!.Items.Select(x => x.Id).Should().Contain(memberId);

            (await AddMemberToRoleRequestAsync(owner, server.Id, role.Id, memberId, ct)).StatusCode.Should().Be(HttpStatusCode.OK);
            response = await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ServerRoleUrl}/{server.Id}/role/{role.Id}/members", owner.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            (await response.Content.ReadFromJsonAsync<PageResult<MemberRoleDto>>(ct))!.Items.Select(x => x.UserId).Should().Equal(member.Id);
            (await GetMyPermissionsAsync(member, server.Id, ct)).Should()
                .BeEquivalentTo(new[] { ServerPermissionType.SendMessages, ServerPermissionType.CreateChannels, ServerPermissionType.AddMembers });

            (await RemoveMemberFromRoleRequestAsync(owner, server.Id, role.Id, memberId, ct)).StatusCode.Should().Be(HttpStatusCode.OK);
            (await GetMyPermissionsAsync(member, server.Id, ct)).Should().BeEquivalentTo(new[] { ServerPermissionType.SendMessages });

            // Delete
            (await SendAuthorizeHttpRequest(HttpMethod.Delete, $"{ServerRoleUrl}/{server.Id}/role/{role.Id}", owner.AccessToken, ct)).StatusCode.Should().Be(HttpStatusCode.OK);
            (await GetRolesAsync(owner, server.Id, ct)).Select(x => x.Id).Should().NotContain(role.Id);
        }

        [Fact]
        public async Task GetUserPermissions_OwnerHasAll_NewMemberOnlySendMessages_OutsiderNothing()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var member = await CreateApiUserAsync("member-user", ct);
            var outsider = await CreateApiUserAsync("outsider-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await JoinApiServerAsync(owner, member, server.Id, ct);

            (await GetMyPermissionsAsync(owner, server.Id, ct)).Should().BeEquivalentTo(AllPermissions);
            (await GetMyPermissionsAsync(member, server.Id, ct)).Should().BeEquivalentTo(new[] { ServerPermissionType.SendMessages });
            (await GetMyPermissionsAsync(outsider, server.Id, ct)).Should().BeEmpty();
        }

        /// <summary>A default member gets 403 Forbidden in every role endpoint, and nothing changes.</summary>
        [Fact]
        public async Task DefaultMember_EveryRoleEndpoint_ReturnsForbidden()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var member = await CreateApiUserAsync("member-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await JoinApiServerAsync(owner, member, server.Id, ct);
            var role = await CreateRoleAsync(owner, server.Id, "Moderators", ct);
            var memberId = await GetServerMemberIdAsync(owner, server.Id, member.Id, ct);

            var responses = new Dictionary<string, HttpResponseMessage>
            {
                ["create"] = await CreateRoleRequestAsync(member, server.Id, "Hackers", ct),
                ["list"] = await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ServerRoleUrl}/{server.Id}/roles", member.AccessToken, ct),
                ["get"] = await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ServerRoleUrl}/{server.Id}/role/{role.Id}", member.AccessToken, ct),
                ["update"] = await SendAuthorizeHttpRequest(HttpMethod.Put, $"{ServerRoleUrl}/{server.Id}/role/{role.Id}", new UpdateRoleRequest { Name = "Hacked" }, member.AccessToken, ct),
                ["delete"] = await SendAuthorizeHttpRequest(HttpMethod.Delete, $"{ServerRoleUrl}/{server.Id}/role/{role.Id}", member.AccessToken, ct),
                ["getPermissions"] = await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ServerRoleUrl}/{server.Id}/role/{role.Id}/permissions", member.AccessToken, ct),
                ["updatePermissions"] = await UpdateRolePermissionsRequestAsync(member, server.Id, role.Id, [ServerPermissionType.SendMessages], [], ct),
                ["addMember"] = await AddMemberToRoleRequestAsync(member, server.Id, role.Id, memberId, ct),
                ["removeMember"] = await RemoveMemberFromRoleRequestAsync(member, server.Id, role.Id, memberId, ct),
                ["members"] = await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ServerRoleUrl}/{server.Id}/role/{role.Id}/members", member.AccessToken, ct),
                ["nonMembers"] = await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ServerRoleUrl}/{server.Id}/role/{role.Id}/nonMembers", member.AccessToken, ct),
            };

            foreach (var (endpoint, response) in responses)
            {
                response.StatusCode.Should().Be(HttpStatusCode.Forbidden, $"a default member cannot use '{endpoint}'");
            }

            (await GetRolesAsync(owner, server.Id, ct)).Should().ContainSingle(x => x.Type == ServerRoleType.Custom)
                .Which.Name.Should().Be("Moderators");
            (await GetMyPermissionsAsync(member, server.Id, ct)).Should().BeEquivalentTo(new[] { ServerPermissionType.SendMessages });
        }

        [Fact]
        public async Task Forbidden_ResponseBody_NamesTheMissingPermission()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var member = await CreateApiUserAsync("member-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await JoinApiServerAsync(owner, member, server.Id, ct);

            var response = await CreateRoleRequestAsync(member, server.Id, "Hackers", ct);

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await response.Content.ReadAsStringAsync(ct)).Should().Contain(nameof(ServerPermissionType.CreateRoles));
        }

        public static TheoryData<ServerPermissionType> RolePermissions =>
        [
            ServerPermissionType.CreateRoles,
            ServerPermissionType.ModifyRoles,
            ServerPermissionType.AssignRoles,
            ServerPermissionType.DeleteRoles,
        ];

        /// <summary>Each role permission only opens its own endpoints.</summary>
        [Theory]
        [MemberData(nameof(RolePermissions))]
        public async Task RolePermission_OnlyAllowsItsOwnEndpoint(ServerPermissionType granted)
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var member = await CreateApiUserAsync("member-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await JoinApiServerAsync(owner, member, server.Id, ct);
            await GrantPermissionsAsync(owner, server.Id, member.Id, ct, granted);
            var ownerMemberId = await GetServerMemberIdAsync(owner, server.Id, owner.Id, ct);

            var toRename = await CreateRoleAsync(owner, server.Id, "to-rename", ct);
            var toAssign = await CreateRoleAsync(owner, server.Id, "to-assign", ct);
            var toDelete = await CreateRoleAsync(owner, server.Id, "to-delete", ct);

            var create = await CreateRoleRequestAsync(member, server.Id, "created", ct);
            var rename = await SendAuthorizeHttpRequest(HttpMethod.Put, $"{ServerRoleUrl}/{server.Id}/role/{toRename.Id}", new UpdateRoleRequest { Name = "renamed" }, member.AccessToken, ct);
            var assign = await AddMemberToRoleRequestAsync(member, server.Id, toAssign.Id, ownerMemberId, ct);
            var delete = await SendAuthorizeHttpRequest(HttpMethod.Delete, $"{ServerRoleUrl}/{server.Id}/role/{toDelete.Id}", member.AccessToken, ct);

            create.StatusCode.Should().Be(granted == ServerPermissionType.CreateRoles ? HttpStatusCode.OK : HttpStatusCode.Forbidden);
            rename.StatusCode.Should().Be(granted == ServerPermissionType.ModifyRoles ? HttpStatusCode.OK : HttpStatusCode.Forbidden);
            assign.StatusCode.Should().Be(granted == ServerPermissionType.AssignRoles ? HttpStatusCode.OK : HttpStatusCode.Forbidden);
            delete.StatusCode.Should().Be(granted == ServerPermissionType.DeleteRoles ? HttpStatusCode.OK : HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task CreateRole_DuplicatedOrEmptyName_ReturnsBadRequest()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await CreateRoleAsync(owner, server.Id, "Moderators", ct);

            (await CreateRoleRequestAsync(owner, server.Id, "moderators", ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await CreateRoleRequestAsync(owner, server.Id, "", ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task SystemRoles_CannotBeRenamedOrDeleted_ReturnsBadRequest()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);

            foreach (var role in (await GetRolesAsync(owner, server.Id, ct)).Where(x => x.Type != ServerRoleType.Custom))
            {
                (await SendAuthorizeHttpRequest(HttpMethod.Put, $"{ServerRoleUrl}/{server.Id}/role/{role.Id}", new UpdateRoleRequest { Name = "renamed" }, owner.AccessToken, ct))
                    .StatusCode.Should().Be(HttpStatusCode.BadRequest);
                (await SendAuthorizeHttpRequest(HttpMethod.Delete, $"{ServerRoleUrl}/{server.Id}/role/{role.Id}", owner.AccessToken, ct))
                    .StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }

            var adminRole = (await GetRolesAsync(owner, server.Id, ct)).Single(x => x.Type == ServerRoleType.Admin);
            (await UpdateRolePermissionsRequestAsync(owner, server.Id, adminRole.Id, [], [ServerPermissionType.SendMessages], ct))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task AddMemberToRole_Twice_ReturnsBadRequest()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            var role = await CreateRoleAsync(owner, server.Id, "Moderators", ct);
            var ownerMemberId = await GetServerMemberIdAsync(owner, server.Id, owner.Id, ct);

            (await AddMemberToRoleRequestAsync(owner, server.Id, role.Id, ownerMemberId, ct)).StatusCode.Should().Be(HttpStatusCode.OK);
            (await AddMemberToRoleRequestAsync(owner, server.Id, role.Id, ownerMemberId, ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task RemoveOwnerFromAdminRole_ReturnsBadRequest()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var admin = await CreateApiUserAsync("admin-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await JoinApiServerAsync(owner, admin, server.Id, ct);
            var adminRole = (await GetRolesAsync(owner, server.Id, ct)).Single(x => x.Type == ServerRoleType.Admin);
            (await AddMemberToRoleRequestAsync(owner, server.Id, adminRole.Id, await GetServerMemberIdAsync(owner, server.Id, admin.Id, ct), ct))
                .StatusCode.Should().Be(HttpStatusCode.OK);
            var ownerMemberId = await GetServerMemberIdAsync(owner, server.Id, owner.Id, ct);

            (await RemoveMemberFromRoleRequestAsync(admin, server.Id, adminRole.Id, ownerMemberId, ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await GetMyPermissionsAsync(owner, server.Id, ct)).Should().BeEquivalentTo(AllPermissions);
        }

        /// <summary>
        /// Security: the owner of server A sends its membership of server B to the Admin role of A.
        /// The API must answer 400 and the user must keep having no management permission in B.
        /// </summary>
        [Fact]
        public async Task AddMemberToRole_MemberOfOtherServer_ReturnsBadRequest_AndDoesNotGrantAdminInTheOtherServer()
        {
            var ct = TestContext.Current.CancellationToken;
            var attacker = await CreateApiUserAsync("attacker-user", ct);
            var ownerB = await CreateApiUserAsync("owner-b-user", ct);
            var serverA = await CreateApiServerAsync(attacker, "server-a", ct);
            var serverB = await CreateApiServerAsync(ownerB, "server-b", ct);
            await JoinApiServerAsync(ownerB, attacker, serverB.Id, ct);
            var attackerMemberB = await GetServerMemberIdAsync(attacker, serverB.Id, attacker.Id, ct);
            var adminRoleA = (await GetRolesAsync(attacker, serverA.Id, ct)).Single(x => x.Type == ServerRoleType.Admin);

            (await AddMemberToRoleRequestAsync(attacker, serverA.Id, adminRoleA.Id, attackerMemberB, ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

            (await GetMyPermissionsAsync(attacker, serverB.Id, ct)).Should().BeEquivalentTo(new[] { ServerPermissionType.SendMessages });
            (await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ServerRoleUrl}/{serverB.Id}/roles", attacker.AccessToken, ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task OwnerOfOtherServer_GetsForbiddenInThisServer()
        {
            var ct = TestContext.Current.CancellationToken;
            var ownerA = await CreateApiUserAsync("owner-a-user", ct);
            var ownerB = await CreateApiUserAsync("owner-b-user", ct);
            await CreateApiServerAsync(ownerA, "server-a", ct);
            var serverB = await CreateApiServerAsync(ownerB, "server-b", ct);
            await JoinApiServerAsync(ownerB, ownerA, serverB.Id, ct);

            (await CreateRoleRequestAsync(ownerA, serverB.Id, "Hackers", ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ServerRoleUrl}/{serverB.Id}/roles", ownerA.AccessToken, ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task RoleOfOtherServer_ThroughThisServer_ReturnsBadRequest()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var serverA = await CreateApiServerAsync(owner, "server-a", ct);
            var serverB = await CreateApiServerAsync(owner, "server-b", ct);
            var roleB = await CreateRoleAsync(owner, serverB.Id, "role-b", ct);

            (await SendAuthorizeHttpRequest(HttpMethod.Put, $"{ServerRoleUrl}/{serverA.Id}/role/{roleB.Id}", new UpdateRoleRequest { Name = "renamed" }, owner.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await SendAuthorizeHttpRequest(HttpMethod.Delete, $"{ServerRoleUrl}/{serverA.Id}/role/{roleB.Id}", owner.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await GetRolesAsync(owner, serverB.Id, ct)).Single(x => x.Id == roleB.Id).Name.Should().Be("role-b");
        }
    }
}
