using Autofac;
using FluentAssertions;
using HootOut.CommonDomain.DefaultValues;
using HootOut.CommonDomain.Persistence;
using HootOut.CommonIntegrationTests.PostgreSQL;
using HootOut.Contracts.ChatServers.Dtos;
using HootOut.Contracts.ChatServers.Requests;
using HootOut.Contracts.Common;
using HootOut.Contracts.MediaFile.Responses;
using HootOut.Contracts.Permissions.Enums;
using HootOut.HootOutAPI.IntegrationTests.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace HootOut.HootOutAPI.IntegrationTests.Controllers
{
    /// <summary>
    /// PUT /api/v1/chatservers/{serverId}: change the name and the profile picture of a server.
    /// </summary>
    [Collection("IntegrationTests")]
    public class ChatServersControllerUpdateTests : PermissionsControllerTestBase, IClassFixture<APIFixture>, IAsyncLifetime
    {
        /// <summary>A valid 1x1 PNG.</summary>
        private static readonly byte[] TinyPng = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

        private readonly ILifetimeScope container;
        private readonly ClearAllTables clearTables;

        public ChatServersControllerUpdateTests(APIFixture apiFixture)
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
        public async Task WithoutToken_ReturnsUnauthorized()
        {
            var ct = TestContext.Current.CancellationToken;

            (await httpClient!.PutAsJsonAsync($"{ServersUrl}/{Guid.NewGuid()}", new UpdateChatServerRequest { Name = "new name" }, ct))
                .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        /// <summary>The same steps as the frontend: upload the image to /api/v1/files and update the server with its id.</summary>
        [Fact]
        public async Task Owner_UploadsPictureAndRenames_EveryMemberSeesIt()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var member = await CreateApiUserAsync("member-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await JoinApiServerAsync(owner, member, server.Id, ct);
            var upload = await UploadPngAsync(owner, ct);

            var response = await UpdateRequestAsync(owner, server.Id, new UpdateChatServerRequest { Name = "renamed server", ProfilePictureId = upload.Id }, ct);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var updated = (await response.Content.ReadFromJsonAsync<ChatServerDto>(ct))!;
            updated.Id.Should().Be(server.Id);
            updated.Name.Should().Be("renamed server");
            updated.ProfilePicture!.MediaFileId.Should().Be(upload.Id);
            updated.ProfilePicture.Url.Should().NotBeNullOrEmpty();

            var seen = await GetServerAsync(member, server.Id, ct);
            seen.Name.Should().Be("renamed server");
            seen.ProfilePicture!.MediaFileId.Should().Be(upload.Id);

            var joined = await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ServersUrl}/joined", member.AccessToken, ct);
            (await joined.Content.ReadFromJsonAsync<PageResult<ChatServerDto>>(ct))!.Items.Single().Name.Should().Be("renamed server");
        }

        [Fact]
        public async Task OnlyTheName_KeepsThePicture()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            var upload = await UploadPngAsync(owner, ct);
            (await UpdateRequestAsync(owner, server.Id, new UpdateChatServerRequest { Name = server.Name, ProfilePictureId = upload.Id }, ct))
                .StatusCode.Should().Be(HttpStatusCode.OK);

            (await UpdateRequestAsync(owner, server.Id, new UpdateChatServerRequest { Name = "only the name" }, ct))
                .StatusCode.Should().Be(HttpStatusCode.OK);

            var current = await GetServerAsync(owner, server.Id, ct);
            current.Name.Should().Be("only the name");
            current.ProfilePicture!.MediaFileId.Should().Be(upload.Id);
        }

        [Fact]
        public async Task MemberWithoutModifyServer_ReturnsForbidden()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var member = await CreateApiUserAsync("member-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await JoinApiServerAsync(owner, member, server.Id, ct);

            (await UpdateRequestAsync(member, server.Id, new UpdateChatServerRequest { Name = "not allowed" }, ct))
                .StatusCode.Should().Be(HttpStatusCode.Forbidden);

            (await GetServerAsync(owner, server.Id, ct)).Name.Should().Be("server-test");
        }

        [Fact]
        public async Task MemberWithModifyServer_ReturnsOk()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var member = await CreateApiUserAsync("member-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await JoinApiServerAsync(owner, member, server.Id, ct);
            await GrantPermissionsAsync(owner, server.Id, member.Id, ct, ServerPermissionType.ModifyServer);

            (await GetMyPermissionsAsync(member, server.Id, ct)).Should().Contain(ServerPermissionType.ModifyServer);
            (await UpdateRequestAsync(member, server.Id, new UpdateChatServerRequest { Name = "by the member" }, ct))
                .StatusCode.Should().Be(HttpStatusCode.OK);

            (await GetServerAsync(owner, server.Id, ct)).Name.Should().Be("by the member");
        }

        [Fact]
        public async Task UserOutsideTheServer_ReturnsBadRequest()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var stranger = await CreateApiUserAsync("stranger-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);

            (await UpdateRequestAsync(stranger, server.Id, new UpdateChatServerRequest { Name = "not allowed" }, ct))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest);

            (await GetServerAsync(owner, server.Id, ct)).Name.Should().Be("server-test");
        }

        [Theory]
        [InlineData("")]
        [InlineData("abcd")]
        public async Task InvalidName_ReturnsBadRequest(string name)
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);

            var response = await UpdateRequestAsync(owner, server.Id, new UpdateChatServerRequest { Name = name }, ct);

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await response.Content.ReadAsStringAsync(ct)).Should().Contain("Name");
        }

        [Fact]
        public async Task PictureOfAnotherUser_ReturnsBadRequest()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var member = await CreateApiUserAsync("member-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await JoinApiServerAsync(owner, member, server.Id, ct);
            var upload = await UploadPngAsync(member, ct);

            var response = await UpdateRequestAsync(owner, server.Id, new UpdateChatServerRequest { Name = server.Name, ProfilePictureId = upload.Id }, ct);

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await response.Content.ReadAsStringAsync(ct)).Should().Contain("ProfilePictureId");
            (await GetServerAsync(owner, server.Id, ct)).ProfilePicture.Should().BeNull();
        }

        private Task<HttpResponseMessage> UpdateRequestAsync(ApiUser user, Guid serverId, UpdateChatServerRequest request, CancellationToken ct)
            => SendAuthorizeHttpRequest(HttpMethod.Put, $"{ServersUrl}/{serverId}", request, user.AccessToken, ct);

        private async Task<ChatServerDto> GetServerAsync(ApiUser user, Guid serverId, CancellationToken ct)
        {
            var response = await SendAuthorizeHttpRequest(HttpMethod.Get, $"{ServersUrl}/{serverId}", user.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return (await response.Content.ReadFromJsonAsync<ChatServerDto>(ct))!;
        }

        private async Task<UploadFileResponse> UploadPngAsync(ApiUser user, CancellationToken ct)
        {
            var form = new MultipartFormDataContent();
            var content = new ByteArrayContent(TinyPng);
            content.Headers.ContentType = MediaTypeHeaderValue.Parse("image/png");
            form.Add(content, "file", "server.png");

            var response = await SendAuthorizeHttpRequestFile(HttpMethod.Post, "/api/v1/files", form, user.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return (await response.Content.ReadFromJsonAsync<UploadFileResponse>(ct))!;
        }
    }
}
