using FluentAssertions;
using HootOut.Contracts.ChatServers.Dtos;
using HootOut.Contracts.ChatServers.Requests;
using HootOut.Contracts.Common;
using HootOut.Contracts.Common.Enums;
using HootOut.Contracts.Permissions.Dtos;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Contracts.Permissions.Requests;
using System.Net;
using System.Net.Http.Json;

namespace HootOut.HootOutAPI.IntegrationTests.Common
{
    /// <summary>
    /// Helpers to prepare server and permission scenarios through the HTTP API, as the frontend does.
    /// </summary>
    public class PermissionsControllerTestBase : TestControllerBase
    {
        protected const string ServersUrl = "/api/v1/chatservers";
        protected const string ServerRoleUrl = "/api/v1/serverrole";
        protected const string ChannelsUrl = "/api/v1/chatchannels";

        protected static readonly ServerPermissionType[] AllPermissions = Enum.GetValues<ServerPermissionType>()
            .Where(x => x != ServerPermissionType.Undefined)
            .ToArray();

        protected sealed record ApiUser(Guid Id, string Username, string AccessToken);

        protected async Task<ApiUser> CreateApiUserAsync(string username, CancellationToken ct)
        {
            var auth = await RegisterAsync(ct, username, $"{username}@test.com");
            auth.AccessToken.Should().NotBeNullOrEmpty();
            return new ApiUser(GetUserIdFromAccessToken(auth.AccessToken), username, auth.AccessToken!);
        }

        protected async Task<ChatServerDto> CreateApiServerAsync(ApiUser owner, string name, CancellationToken ct)
        {
            var response = await SendAuthorizeHttpRequest(HttpMethod.Post, ServersUrl, new CreateChatServerRequest { Name = name }, owner.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return (await response.Content.ReadFromJsonAsync<ChatServerDto>(ct))!;
        }

        /// <summary>The inviter invites the user and the user accepts the invitation.</summary>
        protected async Task JoinApiServerAsync(ApiUser inviter, ApiUser user, Guid serverId, CancellationToken ct)
        {
            var response = await SendAuthorizeHttpRequest(HttpMethod.Post, $"{ServersUrl}/invitation",
                new InviteServerMemberRequest { ChatServerId = serverId, Username = user.Username }, inviter.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var invitation = (await response.Content.ReadFromJsonAsync<ServerInvitationDto>(ct))!;

            response = await SendAuthorizeHttpRequest(HttpMethod.Put, $"{ServersUrl}/invitation",
                new UpdateServerInvitationRequest { Id = invitation.Id, Status = InvitationStatus.Accepted }, user.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        protected async Task<Guid> GetServerMemberIdAsync(ApiUser requester, Guid serverId, Guid userId, CancellationToken ct)
        {
            var response = await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ServersUrl}/{serverId}/members?pageSize=50", requester.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var members = (await response.Content.ReadFromJsonAsync<PageResult<ServerMemberDto>>(ct))!;
            return members.Items.Single(x => x.UserId == userId).Id;
        }

        protected Task<HttpResponseMessage> CreateRoleRequestAsync(ApiUser user, Guid serverId, string name, CancellationToken ct)
            => SendAuthorizeHttpRequest(HttpMethod.Post, $"{ServerRoleUrl}/{serverId}/role/", new CreateRoleRequest { Name = name }, user.AccessToken, ct);

        protected async Task<ServerRoleDto> CreateRoleAsync(ApiUser user, Guid serverId, string name, CancellationToken ct, params ServerPermissionType[] permissions)
        {
            var response = await CreateRoleRequestAsync(user, serverId, name, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var role = (await response.Content.ReadFromJsonAsync<ServerRoleDto>(ct))!;

            if (permissions.Length > 0)
            {
                (await UpdateRolePermissionsRequestAsync(user, serverId, role.Id, permissions, [], ct)).StatusCode.Should().Be(HttpStatusCode.OK);
            }

            return role;
        }

        protected Task<HttpResponseMessage> UpdateRolePermissionsRequestAsync(ApiUser user, Guid serverId, Guid roleId, ServerPermissionType[] add, ServerPermissionType[] remove, CancellationToken ct)
            => SendAuthorizeHttpRequest(HttpMethod.Post, $"{ServerRoleUrl}/{serverId}/role/{roleId}/permissions",
                new UpdateRolePermissionsRequest { AddPermissions = add, RemovePermissions = remove }, user.AccessToken, ct);

        protected Task<HttpResponseMessage> AddMemberToRoleRequestAsync(ApiUser user, Guid serverId, Guid roleId, Guid serverMemberId, CancellationToken ct)
            => SendAuthorizeHttpRequest(HttpMethod.Post, $"{ServerRoleUrl}/{serverId}/role/{roleId}/member",
                new AddMemberToRoleRequest { ServerMemberId = serverMemberId }, user.AccessToken, ct);

        protected Task<HttpResponseMessage> RemoveMemberFromRoleRequestAsync(ApiUser user, Guid serverId, Guid roleId, Guid serverMemberId, CancellationToken ct)
            => SendAuthorizeHttpRequest(HttpMethod.Delete, $"{ServerRoleUrl}/{serverId}/role/{roleId}/member/{serverMemberId}", user.AccessToken, ct);

        /// <summary>The admin creates a role with the permissions and assigns it to the user.</summary>
        protected async Task<ServerRoleDto> GrantPermissionsAsync(ApiUser admin, Guid serverId, Guid userId, CancellationToken ct, params ServerPermissionType[] permissions)
        {
            var role = await CreateRoleAsync(admin, serverId, $"role-{Guid.NewGuid():N}", ct, permissions);
            var memberId = await GetServerMemberIdAsync(admin, serverId, userId, ct);
            (await AddMemberToRoleRequestAsync(admin, serverId, role.Id, memberId, ct)).StatusCode.Should().Be(HttpStatusCode.OK);
            return role;
        }

        protected async Task<List<ServerRoleDto>> GetRolesAsync(ApiUser user, Guid serverId, CancellationToken ct)
        {
            var response = await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ServerRoleUrl}/{serverId}/roles?pageSize=50", user.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return (await response.Content.ReadFromJsonAsync<PageResult<ServerRoleDto>>(ct))!.Items.ToList();
        }

        /// <summary>Removes the user from the Member (default) role, so it has no permission in the server.</summary>
        protected async Task RemoveAllPermissionsAsync(ApiUser admin, Guid serverId, Guid userId, CancellationToken ct)
        {
            var defaultRole = (await GetRolesAsync(admin, serverId, ct)).Single(x => x.Type == ServerRoleType.Default);
            var memberId = await GetServerMemberIdAsync(admin, serverId, userId, ct);
            (await RemoveMemberFromRoleRequestAsync(admin, serverId, defaultRole.Id, memberId, ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        protected async Task<List<ServerPermissionType>> GetMyPermissionsAsync(ApiUser user, Guid serverId, CancellationToken ct)
        {
            var response = await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ServerRoleUrl}/{serverId}/permissions", user.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return (await response.Content.ReadFromJsonAsync<List<ServerPermissionType>>(ct))!;
        }
    }
}
