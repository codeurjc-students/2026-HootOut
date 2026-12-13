using Autofac;
using FluentAssertions;
using HootOut.CommonDomain.DefaultValues;
using HootOut.CommonDomain.Persistence;
using HootOut.CommonIntegrationTests.PostgreSQL;
using HootOut.Contracts.Common.Saver;
using HootOut.Contracts.MediaFile.Responses;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Contracts.ServerStickers;
using HootOut.Contracts.ServerStickers.Dtos;
using HootOut.Contracts.ServerStickers.Requests;
using HootOut.HootOutAPI.IntegrationTests.Common;
using HootOut.MediaFiles.Entities;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace HootOut.HootOutAPI.IntegrationTests.Controllers
{
    /// <summary>
    /// /api/v1/serversticker: custom stickers of a server, with the status codes the frontend receives.
    /// </summary>
    [Collection("IntegrationTests")]
    public class ServerStickerControllerTests : PermissionsControllerTestBase, IClassFixture<APIFixture>, IAsyncLifetime
    {
        private const string StickerUrl = "/api/v1/serversticker";

        /// <summary>A valid 1x1 PNG.</summary>
        private static readonly byte[] TinyPng = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

        private readonly ILifetimeScope container;
        private readonly ClearAllTables clearTables;
        private readonly ISaver<MediaFile> mediaFileSaver;

        public ServerStickerControllerTests(APIFixture apiFixture)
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
            var stickerId = Guid.NewGuid();

            (await httpClient!.GetAsync($"{StickerUrl}/{serverId}/stickers", ct)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await httpClient!.PostAsJsonAsync($"{StickerUrl}/{serverId}/sticker", new CreateServerStickerRequest { Name = "hoot", MediaFileId = Guid.NewGuid() }, ct)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await httpClient!.PutAsJsonAsync($"{StickerUrl}/{serverId}/sticker/{stickerId}", new UpdateServerStickerRequest { Name = "hoot" }, ct)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await httpClient!.DeleteAsync($"{StickerUrl}/{serverId}/sticker/{stickerId}", ct)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        /// <summary>The same steps as the frontend: upload the image to /api/v1/files and create the sticker with its id.</summary>
        [Fact]
        public async Task Owner_UploadsImage_AndManagesTheSticker_ReturnsOk()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            var upload = await UploadPngAsync(owner, ct);

            // Create
            var response = await CreateStickerRequestAsync(owner, server.Id, "Owl party", upload.Id, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var sticker = (await response.Content.ReadFromJsonAsync<ServerStickerDto>(ct))!;
            sticker.Name.Should().Be("Owl party");
            sticker.ChatServerId.Should().Be(server.Id);
            sticker.CreatorId.Should().Be(owner.Id);
            sticker.MediaFileId.Should().Be(upload.Id);
            sticker.ContentType.Should().Be("image/png");
            sticker.Url.Should().NotBeNullOrEmpty();

            // List
            (await GetStickersAsync(owner, server.Id, ct)).Should().ContainSingle().Which.Id.Should().Be(sticker.Id);

            // Rename
            response = await SendAuthorizeHttpRequest(HttpMethod.Put, $"{StickerUrl}/{server.Id}/sticker/{sticker.Id}", new UpdateServerStickerRequest { Name = "owl" }, owner.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var renamed = (await response.Content.ReadFromJsonAsync<ServerStickerDto>(ct))!;
            renamed.Name.Should().Be("owl");
            renamed.Url.Should().NotBeNullOrEmpty();

            // Delete
            (await SendAuthorizeHttpRequest(HttpMethod.Delete, $"{StickerUrl}/{server.Id}/sticker/{sticker.Id}", owner.AccessToken, ct)).StatusCode.Should().Be(HttpStatusCode.OK);
            (await GetStickersAsync(owner, server.Id, ct)).Should().BeEmpty();
        }

        [Fact]
        public async Task DefaultMember_CanList_ButGetsForbiddenWhenManaging()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var member = await CreateApiUserAsync("member-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await JoinApiServerAsync(owner, member, server.Id, ct);
            var sticker = await CreateStickerAsync(owner, server.Id, "hoot", ct);
            var file = await CreateMediaFileAsync(member.Id, ct: ct);

            (await GetStickersAsync(member, server.Id, ct)).Should().ContainSingle();
            (await CreateStickerRequestAsync(member, server.Id, "mine", file.Id, ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await SendAuthorizeHttpRequest(HttpMethod.Put, $"{StickerUrl}/{server.Id}/sticker/{sticker.Id}", new UpdateServerStickerRequest { Name = "renamed" }, member.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await SendAuthorizeHttpRequest(HttpMethod.Delete, $"{StickerUrl}/{server.Id}/sticker/{sticker.Id}", member.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.Forbidden);

            (await GetStickersAsync(owner, server.Id, ct)).Should().ContainSingle().Which.Name.Should().Be("hoot");
        }

        [Fact]
        public async Task MemberWithManageStickers_CanCreateRenameAndDelete()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var member = await CreateApiUserAsync("member-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await JoinApiServerAsync(owner, member, server.Id, ct);
            await GrantPermissionsAsync(owner, server.Id, member.Id, ct, ServerPermissionType.ManageStickers);

            (await GetMyPermissionsAsync(member, server.Id, ct)).Should().Contain(ServerPermissionType.ManageStickers);

            var sticker = await CreateStickerAsync(member, server.Id, "hoot", ct);
            (await SendAuthorizeHttpRequest(HttpMethod.Put, $"{StickerUrl}/{server.Id}/sticker/{sticker.Id}", new UpdateServerStickerRequest { Name = "renamed" }, member.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.OK);
            (await SendAuthorizeHttpRequest(HttpMethod.Delete, $"{StickerUrl}/{server.Id}/sticker/{sticker.Id}", member.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task Outsider_ListGetsBadRequest_AndCreateGetsForbidden()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var outsider = await CreateApiUserAsync("outsider-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await CreateStickerAsync(owner, server.Id, "hoot", ct);
            var file = await CreateMediaFileAsync(outsider.Id, ct: ct);

            (await SendAuthorizeHttpRequest(HttpMethod.Get, $"{StickerUrl}/{server.Id}/stickers", outsider.AccessToken, ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await CreateStickerRequestAsync(outsider, server.Id, "mine", file.Id, ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Theory]
        [InlineData("a")]
        [InlineData("   ")]
        [InlineData("abcdefghijklmnopqrstuvwxyz01234")] // 31 characters
        public async Task Create_InvalidName_ReturnsBadRequest(string name)
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            var file = await CreateMediaFileAsync(owner.Id, ct: ct);

            (await CreateStickerRequestAsync(owner, server.Id, name, file.Id, ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task Create_TooLargeImage_OrNotAnImage_ReturnsBadRequest_ButARepeatedNameIsOk()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            await CreateStickerAsync(owner, server.Id, "hoot", ct);
            var bigFile = await CreateMediaFileAsync(owner.Id, bytesSize: ServerStickerLimits.MaxStickerBytes + 1, ct: ct);
            var textFile = await CreateMediaFileAsync(owner.Id, contentType: "text/plain", ct: ct);
            var okFile = await CreateMediaFileAsync(owner.Id, ct: ct);

            (await CreateStickerRequestAsync(owner, server.Id, "big", bigFile.Id, ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await CreateStickerRequestAsync(owner, server.Id, "text", textFile.Id, ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await CreateStickerRequestAsync(owner, server.Id, "HOOT", okFile.Id, ct)).StatusCode.Should().Be(HttpStatusCode.OK);
            (await GetStickersAsync(owner, server.Id, ct)).Select(x => x.Name).Should().Equal("hoot", "HOOT");
        }

        [Fact]
        public async Task UpdateOrDelete_StickerThatDoesNotExist_ReturnsBadRequest()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var server = await CreateApiServerAsync(owner, "server-test", ct);
            var missing = Guid.NewGuid();

            (await SendAuthorizeHttpRequest(HttpMethod.Put, $"{StickerUrl}/{server.Id}/sticker/{missing}", new UpdateServerStickerRequest { Name = "renamed" }, owner.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await SendAuthorizeHttpRequest(HttpMethod.Delete, $"{StickerUrl}/{server.Id}/sticker/{missing}", owner.AccessToken, ct))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task Stickers_AreOnlyListedInTheirServer()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await CreateApiUserAsync("owner-user", ct);
            var first = await CreateApiServerAsync(owner, "first", ct);
            var second = await CreateApiServerAsync(owner, "second", ct);
            await CreateStickerAsync(owner, first.Id, "first_sticker", ct);
            await CreateStickerAsync(owner, second.Id, "second_sticker", ct);

            (await GetStickersAsync(owner, first.Id, ct)).Select(x => x.Name).Should().Equal("first_sticker");
            (await GetStickersAsync(owner, second.Id, ct)).Select(x => x.Name).Should().Equal("second_sticker");
        }

        private Task<HttpResponseMessage> CreateStickerRequestAsync(ApiUser user, Guid serverId, string name, Guid mediaFileId, CancellationToken ct)
            => SendAuthorizeHttpRequest(HttpMethod.Post, $"{StickerUrl}/{serverId}/sticker", new CreateServerStickerRequest { Name = name, MediaFileId = mediaFileId }, user.AccessToken, ct);

        private async Task<ServerStickerDto> CreateStickerAsync(ApiUser user, Guid serverId, string name, CancellationToken ct)
        {
            var file = await CreateMediaFileAsync(user.Id, ct: ct);
            var response = await CreateStickerRequestAsync(user, serverId, name, file.Id, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return (await response.Content.ReadFromJsonAsync<ServerStickerDto>(ct))!;
        }

        private async Task<List<ServerStickerDto>> GetStickersAsync(ApiUser user, Guid serverId, CancellationToken ct)
        {
            var response = await SendAuthorizeHttpRequest(HttpMethod.Get, $"{StickerUrl}/{serverId}/stickers", user.AccessToken, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return (await response.Content.ReadFromJsonAsync<List<ServerStickerDto>>(ct))!;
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
            mediaFile.FileName = $"sticker-{mediaFile.Id}.png";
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
