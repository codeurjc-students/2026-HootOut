using Autofac;
using FluentAssertions;
using HootOut.CommonDomain.DefaultValues;
using HootOut.CommonDomain.Persistence;
using HootOut.CommonIntegrationTests.PostgreSQL;
using HootOut.Contracts.Common.Saver;
using HootOut.Contracts.MediaFile.Responses;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Contracts.ServerEmojis;
using HootOut.Contracts.ServerEmojis.Dtos;
using HootOut.Contracts.ServerEmojis.Requests;
using HootOut.HootOutAPI.IntegrationTests.Common;
using HootOut.MediaFiles.Entities;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace HootOut.HootOutAPI.IntegrationTests.Controllers
{
    /// <summary>
    /// /api/v1/serveremoji: custom emojis of a server, with the status codes the frontend receives.
    /// </summary>
    [Collection("IntegrationTests")]
    public class ServerEmojiControllerTests : PermissionsControllerTestBase, IClassFixture<APIFixture>, IAsyncLifetime
    {
        private const string EmojiUrl = "/api/v1/serveremoji";

        /// <summary>A valid 1x1 PNG.</summary>
        private static readonly byte[] TinyPng = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

        private readonly ILifetimeScope container;
        private readonly ClearAllTables clearTables;
        private readonly ISaver<MediaFile> mediaFileSaver;

        public ServerEmojiControllerTests(APIFixture apiFixture)
        {
            httpClient = apiFixture.CreateHttpsClient();
            container = apiFixture.AutofacRoot.BeginLifetimeScope();

            var testPersistenceProvider = container.Resolve<IPersistenceProvider>();
            Assert.Same(apiFixture.PostgreSQLProvider, testPersistenceProvider);

            clearTables = container.Resolve<ClearAllTables>();
            mediaFileSaver = container.Resolve<ISaver<MediaFile>>();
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
            var emojiId = Guid.NewGuid();

            (await httpClient!.GetAsync($"{EmojiUrl}/{serverId}/emojis", ct)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await httpClient!.PostAsJsonAsync($"{EmojiUrl}/{serverId}/emoji", new CreateServerEmojiRequest { Name = "hoot", MediaFileId = Guid.NewGuid() }, ct)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await httpClient!.PutAsJsonAsync($"{EmojiUrl}/{serverId}/emoji/{emojiId}", new UpdateServerEmojiRequest { Name = "hoot" }, ct)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await httpClient!.DeleteAsync($"{EmojiUrl}/{serverId}/emoji/{emojiId}", ct)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        /// <summary>The same steps as the frontend: upload the image to /api/v1/files and create the emoji with its id.</summary>
        [Fact]
        public async Task Owner_UploadsImage_AndManagesTheEmoji_ReturnsOk()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            var upload = await UploadPngAsync(owner, ct);

            // Create
            var response = await CreateEmojiRequestAsync(owner, server.Id, "owl_party", upload.Id, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var emoji = (await response.Content.ReadFromJsonAsync<ServerEmojiDto>(ct))!;
            emoji.Name.Should().Be("owl_party");
            emoji.ChatServerId.Should().Be(server.Id);
            emoji.CreatorId.Should().Be(owner.Id);
            emoji.MediaFileId.Should().Be(upload.Id);
            emoji.ContentType.Should().Be("image/png");
            emoji.Url.Should().NotBeNullOrEmpty();

            // List
            (await GetEmojisAsync(owner, server.Id, ct)).Should().ContainSingle().Which.Id.Should().Be(emoji.Id);

            // Rename
            response = await SendAuthorizeHttpRequest(HttpMethod.Put, $"{EmojiUrl}/{server.Id}/emoji/{emoji.Id}", new UpdateServerEmojiRequest { Name = "owl" }, owner.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var renamed = (await response.Content.ReadFromJsonAsync<ServerEmojiDto>(ct))!;
            renamed.Name.Should().Be("owl");
            renamed.Url.Should().NotBeNullOrEmpty();

            // Delete
            (await SendAuthorizeHttpRequest(HttpMethod.Delete, $"{EmojiUrl}/{server.Id}/emoji/{emoji.Id}", owner.AccessToken, ct)).StatusCode.Should().Be(HttpStatusCode.OK);
            (await GetEmojisAsync(owner, server.Id, ct)).Should().BeEmpty();
        }

        [Fact]
        public async Task DefaultMember_CanList_ButGetsForbiddenWhenManaging()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var member = await CreateApiUserAsync("member-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await JoinApiServerAsync(owner, member, server.Id, ct);
            var emoji = await CreateEmojiAsync(owner, server.Id, "hoot", ct);
            var file = await CreateMediaFileAsync(member.Id, ct: ct);

            (await GetEmojisAsync(member, server.Id, ct)).Should().ContainSingle();
            (await CreateEmojiRequestAsync(member, server.Id, "mine", file.Id, ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await SendAuthorizeHttpRequest(HttpMethod.Put, $"{EmojiUrl}/{server.Id}/emoji/{emoji.Id}", new UpdateServerEmojiRequest { Name = "renamed" }, member.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await SendAuthorizeHttpRequest(HttpMethod.Delete, $"{EmojiUrl}/{server.Id}/emoji/{emoji.Id}", member.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.Forbidden);

            (await GetEmojisAsync(owner, server.Id, ct)).Should().ContainSingle().Which.Name.Should().Be("hoot");
        }

        [Fact]
        public async Task MemberWithManageEmojis_CanCreateRenameAndDelete()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var member = await CreateApiUserAsync("member-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await JoinApiServerAsync(owner, member, server.Id, ct);
            await GrantPermissionsAsync(owner, server.Id, member.Id, ct, ServerPermissionType.ManageEmojis);

            (await GetMyPermissionsAsync(member, server.Id, ct)).Should().Contain(ServerPermissionType.ManageEmojis);

            var emoji = await CreateEmojiAsync(member, server.Id, "hoot", ct);
            (await SendAuthorizeHttpRequest(HttpMethod.Put, $"{EmojiUrl}/{server.Id}/emoji/{emoji.Id}", new UpdateServerEmojiRequest { Name = "renamed" }, member.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.OK);
            (await SendAuthorizeHttpRequest(HttpMethod.Delete, $"{EmojiUrl}/{server.Id}/emoji/{emoji.Id}", member.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task Outsider_ListGetsBadRequest_AndCreateGetsForbidden()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var outsider = await CreateApiUserAsync("outsider-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await CreateEmojiAsync(owner, server.Id, "hoot", ct);
            var file = await CreateMediaFileAsync(outsider.Id, ct: ct);

            (await SendAuthorizeHttpRequest(HttpMethod.Get, $"{EmojiUrl}/{server.Id}/emojis", outsider.AccessToken, ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await CreateEmojiRequestAsync(outsider, server.Id, "mine", file.Id, ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Theory]
        [InlineData("a")]
        [InlineData("with space")]
        [InlineData("abcdefghijklmnopqrstuvwxyz0123456")]
        public async Task Create_InvalidName_ReturnsBadRequest(string name)
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            var file = await CreateMediaFileAsync(owner.Id, ct: ct);

            (await CreateEmojiRequestAsync(owner, server.Id, name, file.Id, ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task Create_DuplicateName_TooLargeImage_OrNotAnImage_ReturnsBadRequest()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await CreateEmojiAsync(owner, server.Id, "hoot", ct);
            var bigFile = await CreateMediaFileAsync(owner.Id, bytesSize: ServerEmojiLimits.MaxEmojiBytes + 1, ct: ct);
            var textFile = await CreateMediaFileAsync(owner.Id, contentType: "text/plain", ct: ct);
            var okFile = await CreateMediaFileAsync(owner.Id, ct: ct);

            (await CreateEmojiRequestAsync(owner, server.Id, "HOOT", okFile.Id, ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await CreateEmojiRequestAsync(owner, server.Id, "big", bigFile.Id, ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await CreateEmojiRequestAsync(owner, server.Id, "text", textFile.Id, ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await GetEmojisAsync(owner, server.Id, ct)).Should().ContainSingle();
        }

        [Fact]
        public async Task UpdateOrDelete_EmojiThatDoesNotExist_ReturnsBadRequest()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            var missing = Guid.NewGuid();

            (await SendAuthorizeHttpRequest(HttpMethod.Put, $"{EmojiUrl}/{server.Id}/emoji/{missing}", new UpdateServerEmojiRequest { Name = "renamed" }, owner.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await SendAuthorizeHttpRequest(HttpMethod.Delete, $"{EmojiUrl}/{server.Id}/emoji/{missing}", owner.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task Emojis_AreOnlyListedInTheirServer()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var first = await CreateApiServerAsync(owner, "first", ct);
            var second = await CreateApiServerAsync(owner, "second", ct);
            await CreateEmojiAsync(owner, first.Id, "first_emoji", ct);
            await CreateEmojiAsync(owner, second.Id, "second_emoji", ct);

            (await GetEmojisAsync(owner, first.Id, ct)).Select(x => x.Name).Should().Equal("first_emoji");
            (await GetEmojisAsync(owner, second.Id, ct)).Select(x => x.Name).Should().Equal("second_emoji");
        }

        private Task<HttpResponseMessage> CreateEmojiRequestAsync(ApiUser user, Guid serverId, string name, Guid mediaFileId, CancellationToken ct)
            => SendAuthorizeHttpRequest(HttpMethod.Post, $"{EmojiUrl}/{serverId}/emoji", new CreateServerEmojiRequest { Name = name, MediaFileId = mediaFileId }, user.AccessToken, ct);

        private async Task<ServerEmojiDto> CreateEmojiAsync(ApiUser user, Guid serverId, string name, CancellationToken ct)
        {
            var file = await CreateMediaFileAsync(user.Id, ct: ct);
            var response = await CreateEmojiRequestAsync(user, serverId, name, file.Id, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return (await response.Content.ReadFromJsonAsync<ServerEmojiDto>(ct))!;
        }

        private async Task<List<ServerEmojiDto>> GetEmojisAsync(ApiUser user, Guid serverId, CancellationToken ct)
        {
            var response = await SendAuthorizeHttpRequest(HttpMethod.Get, $"{EmojiUrl}/{serverId}/emojis", user.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return (await response.Content.ReadFromJsonAsync<List<ServerEmojiDto>>(ct))!;
        }

        private async Task<UploadFileResponse> UploadPngAsync(ApiUser user, CancellationToken ct)
        {
            var form = new MultipartFormDataContent();
            var content = new ByteArrayContent(TinyPng);
            content.Headers.ContentType = MediaTypeHeaderValue.Parse("image/png");
            form.Add(content, "file", "owl.png");

            var response = await SendAuthorizeHttpRequestFile(HttpMethod.Post, "/api/v1/files", form, user.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return (await response.Content.ReadFromJsonAsync<UploadFileResponse>(ct))!;
        }

        private async Task<MediaFile> CreateMediaFileAsync(Guid ownerId, string contentType = "image/png", long bytesSize = 1024, CancellationToken ct = default)
        {
            var mediaFile = Persistable.CreateNew<MediaFile>();
            mediaFile.FileName = $"emoji-{mediaFile.Id}.png";
            mediaFile.Checksum = Guid.NewGuid().ToString("N");
            mediaFile.ContentType = contentType;
            mediaFile.BytesSize = bytesSize;
            mediaFile.Url = $"http://localhost/media/{mediaFile.Id}";
            mediaFile.OwnerId = ownerId;
            await mediaFileSaver.SaveAsync(mediaFile, ct);
            return mediaFile;
        }
    }
}
