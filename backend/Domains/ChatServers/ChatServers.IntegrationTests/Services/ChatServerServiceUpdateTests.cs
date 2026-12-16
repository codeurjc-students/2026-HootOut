using Autofac;
using Dapper;
using FluentAssertions;
using FluentValidation;
using HootOut.CommonDomain.DefaultValues;
using HootOut.CommonDomain.Persistence;
using HootOut.CommonIntegrationTests.Permissions;
using HootOut.CommonIntegrationTests.PostgreSQL;
using HootOut.CommonIntegrationTests.S3;
using HootOut.Contracts.ChatServers.Dtos;
using HootOut.Contracts.ChatServers.Requests;
using HootOut.Contracts.ChatServers.Services;
using HootOut.Contracts.Common;
using HootOut.Contracts.Common.Exceptions;
using HootOut.Contracts.Common.Saver;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Contracts.Users.Dtos;
using HootOut.MediaFiles.Entities;

namespace HootOut.ChatServers.IntegrationTests.Services
{
    /// <summary>
    /// Changing the name and the profile picture of a server: who can do it, which values are valid
    /// and what the other users see after the change.
    /// </summary>
    [Collection("IntegrationTests")]
    public class ChatServerServiceUpdateTests : IClassFixture<PostgresTestContainer>, IClassFixture<TestS3Container>, IAsyncLifetime
    {
        private readonly IContainer container;
        private readonly ClearAllTables clearTables;
        private readonly IChatServerService chatServerService;
        private readonly ISaver<MediaFile> mediaFileSaver;
        private readonly IPersistenceProvider provider;
        private readonly ServerPermissionsTestHelper permissions;

        public ChatServerServiceUpdateTests(PostgresTestContainer postgresContainer)
        {
            var builder = postgresContainer.RegisterTestPersistenceProvider();
            container = builder.Build();

            provider = container.Resolve<IPersistenceProvider>();
            Assert.Same(postgresContainer.postgreSQLProvider, provider);

            clearTables = container.Resolve<ClearAllTables>();
            var defaultValues = container.Resolve<IEnumerable<IDefaultValues>>().OrderBy(x => x.Priority);

            foreach (var value in defaultValues)
            {
                value.InitAsync().Wait();
            }

            chatServerService = container.Resolve<IChatServerService>();
            mediaFileSaver = container.Resolve<ISaver<MediaFile>>();
            permissions = new ServerPermissionsTestHelper(container);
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

        #region Name

        [Fact]
        public async Task Owner_RenamesServer_EveryMemberSeesTheNewName()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);

            var updated = await chatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = "New server name" }, owner.Id, ct);

            updated.Id.Should().Be(server.Id);
            updated.Name.Should().Be("New server name");
            updated.OwnerId.Should().Be(owner.Id);
            updated.Description.Should().Be(server.Description);
            updated.CreatedAt.Should().BeCloseTo(server.CreatedAt, TimeSpan.FromMilliseconds(1));
            updated.ModifiedAt.Should().BeAfter(server.ModifiedAt);

            (await chatServerService.GetServerDtoByIdAsync(server.Id, member.Id, ct))!.Name.Should().Be("New server name");
            (await chatServerService.GetServerDtosByUserIdAsync(new PageRequest(), member.Id, ct)).Items.Single().Name.Should().Be("New server name");
        }

        [Fact]
        public async Task Rename_KeepsTheChannelsAndThePicture()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await permissions.CreateUserAsync(ct: ct);
            var picture = await CreateMediaFileAsync(owner.Id, ct: ct);
            var server = await chatServerService.CreateChatServerAsync(new CreateChatServerRequest { Name = "server", ProfilePictureId = picture.Id }, owner.Id, ct);
            var channelsService = container.Resolve<HootOut.Contracts.ChatChannels.Services.IChatChannelsService>();
            await channelsService.CreateChatChannelAsync(new HootOut.Contracts.ChatChannels.Requests.CreateChatChannelRequest { Name = "general", ChatServerId = server.Id }, owner.Id, ct);

            var updated = await chatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = "renamed" }, owner.Id, ct);

            updated.ProfilePicture.Should().NotBeNull();
            updated.ProfilePicture!.MediaFileId.Should().Be(picture.Id);
            updated.ProfilePicture.Url.Should().NotBeNullOrEmpty();
            updated.Channels.Select(x => x.Name).Should().Equal("general");
        }

        [Fact]
        public async Task Rename_TrimsTheName()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, _) = await CreateServerWithMemberAsync(ct);

            var updated = await chatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = "   spaced name   " }, owner.Id, ct);

            updated.Name.Should().Be("spaced name");
        }

        [Fact]
        public async Task Rename_ToTheSameName_IsAllowed()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, _) = await CreateServerWithMemberAsync(ct);

            var updated = await chatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = server.Name }, owner.Id, ct);

            updated.Name.Should().Be(server.Name);
        }

        [Theory]
        [InlineData("")]
        [InlineData("     ")]
        [InlineData("abcd")]
        [InlineData("  abcd  ")]
        public async Task Rename_TooShortOrEmpty_Fails(string name)
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, _) = await CreateServerWithMemberAsync(ct);

            (await FluentActions.Awaiting(() => chatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = name }, owner.Id, ct))
                .Should().ThrowAsync<ValidationException>())
                .Which.Errors.Should().Contain(x => x.PropertyName == "Name");

            await ShouldBeUnchangedAsync(server, owner.Id, ct);
        }

        [Fact]
        public async Task Rename_WithFiftyCharacters_IsAllowed_AndFiftyOneFails()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, _) = await CreateServerWithMemberAsync(ct);

            var updated = await chatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = new string('a', 50) }, owner.Id, ct);
            updated.Name.Should().HaveLength(50);

            await FluentActions.Awaiting(() => chatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = new string('b', 51) }, owner.Id, ct))
                .Should().ThrowAsync<ValidationException>();
            (await chatServerService.GetServerDtoByIdAsync(server.Id, owner.Id, ct))!.Name.Should().Be(new string('a', 50));
        }

        [Fact]
        public async Task Rename_OnlyChangesThatServer()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, _) = await CreateServerWithMemberAsync(ct);
            var other = await permissions.CreateServerAsync(owner.Id, "other server", ct);

            await chatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = "renamed" }, owner.Id, ct);

            (await chatServerService.GetServerDtoByIdAsync(other.Id, owner.Id, ct))!.Name.Should().Be("other server");
        }

        #endregion

        #region Profile picture

        [Theory]
        [InlineData("image/png")]
        [InlineData("image/jpeg")]
        [InlineData("image/webp")]
        [InlineData("image/tiff")]
        [InlineData("image/bmp")]
        [InlineData("IMAGE/PNG")]
        public async Task ChangePicture_AllowedTypes(string contentType)
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var picture = await CreateMediaFileAsync(owner.Id, contentType, ct);

            var updated = await chatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = server.Name, ProfilePictureId = picture.Id }, owner.Id, ct);

            updated.ProfilePicture.Should().NotBeNull();
            updated.ProfilePicture!.MediaFileId.Should().Be(picture.Id);
            updated.ProfilePicture.FileName.Should().Be(picture.FileName);
            updated.ProfilePicture.Url.Should().NotBeNullOrEmpty();

            var seenByMember = await chatServerService.GetServerDtoByIdAsync(server.Id, member.Id, ct);
            seenByMember!.ProfilePicture!.MediaFileId.Should().Be(picture.Id);
        }

        [Fact]
        public async Task ChangeNameAndPicture_AtOnce()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, _) = await CreateServerWithMemberAsync(ct);
            var picture = await CreateMediaFileAsync(owner.Id, ct: ct);

            var updated = await chatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = "both changed", ProfilePictureId = picture.Id }, owner.Id, ct);

            updated.Name.Should().Be("both changed");
            updated.ProfilePicture!.MediaFileId.Should().Be(picture.Id);
        }

        [Fact]
        public async Task ChangePicture_ReplacesThePreviousOne()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, _) = await CreateServerWithMemberAsync(ct);
            var first = await CreateMediaFileAsync(owner.Id, ct: ct);
            var second = await CreateMediaFileAsync(owner.Id, ct: ct);

            await chatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = server.Name, ProfilePictureId = first.Id }, owner.Id, ct);
            var updated = await chatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = server.Name, ProfilePictureId = second.Id }, owner.Id, ct);

            updated.ProfilePicture!.MediaFileId.Should().Be(second.Id);
            (await chatServerService.GetServerDtosByUserIdAsync(new PageRequest(), owner.Id, ct)).Items.Single().ProfilePicture!.MediaFileId.Should().Be(second.Id);
        }

        [Theory]
        [InlineData("image/svg+xml")]
        [InlineData("image/gif")]
        [InlineData("application/pdf")]
        [InlineData("text/html")]
        public async Task ChangePicture_TypeNotAllowed_Fails(string contentType)
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, _) = await CreateServerWithMemberAsync(ct);
            var picture = await CreateMediaFileAsync(owner.Id, contentType, ct);

            await ShouldFailOnPictureAsync(server, owner.Id, picture.Id, ct);
        }

        [Fact]
        public async Task ChangePicture_UploadedByAnotherUser_Fails()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var picture = await CreateMediaFileAsync(member.Id, ct: ct);

            await ShouldFailOnPictureAsync(server, owner.Id, picture.Id, ct);
        }

        [Fact]
        public async Task ChangePicture_ThatDoesNotExist_Fails()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, _) = await CreateServerWithMemberAsync(ct);

            await ShouldFailOnPictureAsync(server, owner.Id, Guid.NewGuid(), ct);
        }

        [Fact]
        public async Task ChangePicture_Deleted_Fails()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, _) = await CreateServerWithMemberAsync(ct);
            var picture = await CreateMediaFileAsync(owner.Id, ct: ct);
            await using (var conn = await provider.OpenConnectionAsync(ct))
            {
                await conn.ExecuteAsync(new CommandDefinition(
                    """UPDATE "HootOut"."MediaFile" SET "Deleted" = true WHERE "Id" = @Id""", new { picture.Id }, cancellationToken: ct));
            }

            await ShouldFailOnPictureAsync(server, owner.Id, picture.Id, ct);
        }

        [Fact]
        public async Task ChangePicture_EmptyId_Fails()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, _) = await CreateServerWithMemberAsync(ct);

            await ShouldFailOnPictureAsync(server, owner.Id, Guid.Empty, ct);
        }

        [Fact]
        public async Task InvalidPicture_DoesNotChangeTheName()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, _) = await CreateServerWithMemberAsync(ct);
            var svg = await CreateMediaFileAsync(owner.Id, "image/svg+xml", ct);

            await FluentActions.Awaiting(() => chatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = "never saved", ProfilePictureId = svg.Id }, owner.Id, ct))
                .Should().ThrowAsync<ValidationException>();

            await ShouldBeUnchangedAsync(server, owner.Id, ct);
        }

        #endregion

        #region Permissions

        [Fact]
        public async Task MemberWithModifyServer_CanChangeNameAndPicture()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            await permissions.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, ServerPermissionType.ModifyServer);
            var picture = await CreateMediaFileAsync(member.Id, ct: ct);

            var updated = await chatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = "by the member", ProfilePictureId = picture.Id }, member.Id, ct);

            updated.Name.Should().Be("by the member");
            updated.ProfilePicture!.MediaFileId.Should().Be(picture.Id);
        }

        [Fact]
        public async Task MemberWithoutModifyServer_IsForbidden()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, member) = await CreateServerWithMemberAsync(ct);

            (await FluentActions.Awaiting(() => chatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = "not allowed" }, member.Id, ct))
                .Should().ThrowAsync<ForbiddenException>())
                .Which.RequiredPermission.Should().Be(ServerPermissionType.ModifyServer);

            await ShouldBeUnchangedAsync(server, member.Id, ct);
        }

        [Fact]
        public async Task MemberWithEveryOtherPermission_IsForbidden()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var others = ServerPermissionsTestHelper.AllPermissions.Where(x => x != ServerPermissionType.ModifyServer).ToArray();
            await permissions.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, others);

            await FluentActions.Awaiting(() => chatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = "not allowed" }, member.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();
        }

        [Fact]
        public async Task MemberWithoutPermission_IsForbiddenBeforeTheRequestIsChecked()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, member) = await CreateServerWithMemberAsync(ct);

            // An invalid name and a picture that does not exist: the missing permission is what fails
            await FluentActions.Awaiting(() => chatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = "", ProfilePictureId = Guid.NewGuid() }, member.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();
        }

        [Fact]
        public async Task MemberThatLosesModifyServer_CannotChangeItAnymore()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var role = await permissions.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, ServerPermissionType.ModifyServer);
            await chatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = "first change" }, member.Id, ct);

            await permissions.PermissionsService.DeleteServerRoleAsync(server.Id, role.Id, owner.Id, ct);

            await FluentActions.Awaiting(() => chatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = "second change" }, member.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();
            (await chatServerService.GetServerDtoByIdAsync(server.Id, owner.Id, ct))!.Name.Should().Be("first change");
        }

        [Fact]
        public async Task AdminRole_HasModifyServer_DefaultRoleDoesNot()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);

            (await permissions.GetUserPermissionsAsync(server.Id, owner.Id, ct)).Should().Contain(ServerPermissionType.ModifyServer);
            (await permissions.GetUserPermissionsAsync(server.Id, member.Id, ct)).Should().NotContain(ServerPermissionType.ModifyServer);
        }

        [Fact]
        public async Task UserOutsideTheServer_Fails()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, _) = await CreateServerWithMemberAsync(ct);
            var stranger = await permissions.CreateUserAsync(ct: ct);
            // Not even the owner of another server
            await permissions.CreateServerAsync(stranger.Id, "stranger server", ct);

            await FluentActions.Awaiting(() => chatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = "not allowed" }, stranger.Id, ct))
                .Should().ThrowAsync<ValidationException>();

            await ShouldBeUnchangedAsync(server, owner.Id, ct);
        }

        [Fact]
        public async Task KickedMember_Fails_EvenIfItHadModifyServer()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            await permissions.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, ServerPermissionType.ModifyServer);
            var memberId = await permissions.GetServerMemberIdAsync(server.Id, member.Id, ct);
            await chatServerService.KickServerMemberAsync(server.Id, memberId, owner.Id, ct);

            await FluentActions.Awaiting(() => chatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = "not allowed" }, member.Id, ct))
                .Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task ServerThatDoesNotExist_Fails()
        {
            var ct = TestContext.Current.CancellationToken;
            var user = await permissions.CreateUserAsync(ct: ct);

            await FluentActions.Awaiting(() => chatServerService.UpdateChatServerAsync(Guid.NewGuid(), new UpdateChatServerRequest { Name = "not allowed" }, user.Id, ct))
                .Should().ThrowAsync<ValidationException>();
        }

        #endregion

        #region Helpers

        private async Task<(ChatServerDto server, UserDto owner, UserDto member)> CreateServerWithMemberAsync(CancellationToken ct)
        {
            var owner = await permissions.CreateUserAsync(ct: ct);
            var member = await permissions.CreateUserAsync(ct: ct);
            var server = await permissions.CreateServerAsync(owner.Id, "original name", ct);
            await permissions.JoinServerAsync(server.Id, owner.Id, member, ct);
            return (server, owner, member);
        }

        private async Task<MediaFile> CreateMediaFileAsync(Guid ownerId, string contentType = "image/png", CancellationToken ct = default)
        {
            var mediaFile = Persistable.CreateNew<MediaFile>();
            mediaFile.FileName = $"server-{mediaFile.Id}.png";
            mediaFile.Checksum = Guid.NewGuid().ToString("N");
            mediaFile.ContentType = contentType;
            mediaFile.BytesSize = 1024;
            mediaFile.Url = $"http://localhost/media/{mediaFile.Id}";
            mediaFile.OwnerId = ownerId;
            await mediaFileSaver.SaveAsync(mediaFile, ct);
            return mediaFile;
        }

        private async Task ShouldFailOnPictureAsync(ChatServerDto server, Guid userId, Guid pictureId, CancellationToken ct)
        {
            (await FluentActions.Awaiting(() => chatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = server.Name, ProfilePictureId = pictureId }, userId, ct))
                .Should().ThrowAsync<ValidationException>())
                .Which.Errors.Should().Contain(x => x.PropertyName == "ProfilePictureId");

            await ShouldBeUnchangedAsync(server, userId, ct);
        }

        private async Task ShouldBeUnchangedAsync(ChatServerDto server, Guid userId, CancellationToken ct)
        {
            var current = await chatServerService.GetServerDtoByIdAsync(server.Id, userId, ct);
            current!.Name.Should().Be(server.Name);
            (current.ProfilePicture?.MediaFileId).Should().Be(server.ProfilePicture?.MediaFileId);
            current.ModifiedAt.Should().BeCloseTo(server.ModifiedAt, TimeSpan.FromMilliseconds(1));
        }

        #endregion
    }
}
