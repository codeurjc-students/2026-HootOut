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
using HootOut.Contracts.Common.Exceptions;
using HootOut.Contracts.Common.Saver;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Contracts.ServerStickers;
using HootOut.Contracts.ServerStickers.Dtos;
using HootOut.Contracts.ServerStickers.Requests;
using HootOut.Contracts.ServerStickers.Services;
using HootOut.Contracts.Users.Dtos;
using HootOut.MediaFiles.Entities;

namespace HootOut.ServerStickers.IntegrationTests.Services
{
    /// <summary>
    /// Integration tests of <see cref="IServerStickerService"/> against a real PostgreSQL:
    /// permissions, validation of names and images, the limit per server and isolation between servers.
    /// </summary>
    [Collection("IntegrationTests")]
    public class ServerStickerServiceTests : IClassFixture<PostgresTestContainer>, IClassFixture<TestS3Container>, IAsyncLifetime
    {
        private readonly IContainer container;
        private readonly ClearAllTables clearTables;
        private readonly IPersistenceProvider provider;
        private readonly IEnumerable<IDefaultValues> defaultValues;

        private readonly IServerStickerService stickerService;
        private readonly ISaver<MediaFile> mediaFileSaver;
        private readonly ServerPermissionsTestHelper helper;

        public ServerStickerServiceTests(PostgresTestContainer postgresContainer)
        {
            var builder = postgresContainer.RegisterTestPersistenceProvider();
            container = builder.Build();

            provider = container.Resolve<IPersistenceProvider>();
            Assert.Same(postgresContainer.postgreSQLProvider, provider);

            clearTables = container.Resolve<ClearAllTables>();
            defaultValues = container.Resolve<IEnumerable<IDefaultValues>>().OrderBy(x => x.Priority).ToList();

            foreach (var value in defaultValues)
            {
                value.InitAsync().Wait();
            }

            stickerService = container.Resolve<IServerStickerService>();
            mediaFileSaver = container.Resolve<ISaver<MediaFile>>();
            helper = new ServerPermissionsTestHelper(container);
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

        #region Create

        [Fact]
        public async Task Create_Owner_ReturnsStickerWithSignedUrl()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var file = await CreateMediaFileAsync(owner.Id, ct: ct);

            var sticker = await stickerService.CreateServerStickerAsync(
                new CreateServerStickerRequest { Name = "owl_party", MediaFileId = file.Id }, server.Id, owner.Id, ct);

            sticker.Id.Should().NotBeEmpty();
            sticker.Name.Should().Be("owl_party");
            sticker.ChatServerId.Should().Be(server.Id);
            sticker.CreatorId.Should().Be(owner.Id);
            sticker.MediaFileId.Should().Be(file.Id);
            sticker.ContentType.Should().Be("image/png");
            sticker.FileName.Should().Be(file.FileName);
            sticker.Url.Should().Contain(file.Id.ToString());

            var list = await stickerService.GetServerStickersAsync(server.Id, owner.Id, ct);
            list.Should().ContainSingle().Which.Id.Should().Be(sticker.Id);
        }

        [Fact]
        public async Task Create_MemberWithManageStickersRole_Succeeds()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var member = await JoinAsync(server.Id, owner.Id, ct);
            await helper.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, ServerPermissionType.ManageStickers);
            var file = await CreateMediaFileAsync(member.Id, ct: ct);

            var sticker = await stickerService.CreateServerStickerAsync(
                new CreateServerStickerRequest { Name = "hoot", MediaFileId = file.Id }, server.Id, member.Id, ct);

            sticker.CreatorId.Should().Be(member.Id);
        }

        [Fact]
        public async Task Create_MemberWithoutPermission_ThrowsForbidden()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var member = await JoinAsync(server.Id, owner.Id, ct);
            var file = await CreateMediaFileAsync(member.Id, ct: ct);

            var act = () => stickerService.CreateServerStickerAsync(
                new CreateServerStickerRequest { Name = "hoot", MediaFileId = file.Id }, server.Id, member.Id, ct);

            (await act.Should().ThrowAsync<ForbiddenException>())
                .Which.RequiredPermission.Should().Be(ServerPermissionType.ManageStickers);
            (await stickerService.GetServerStickersAsync(server.Id, owner.Id, ct)).Should().BeEmpty();
        }

        [Fact]
        public async Task Create_NonMember_ThrowsForbidden()
        {
            var ct = TestContext.Current.CancellationToken;
            var (_, server) = await CreateServerAsync(ct);
            var stranger = await helper.CreateUserAsync(ct: ct);
            var file = await CreateMediaFileAsync(stranger.Id, ct: ct);

            var act = () => stickerService.CreateServerStickerAsync(
                new CreateServerStickerRequest { Name = "hoot", MediaFileId = file.Id }, server.Id, stranger.Id, ct);

            await act.Should().ThrowAsync<ForbiddenException>();
        }

        [Theory]
        [InlineData("")]
        [InlineData("a")]
        [InlineData("   ")]
        [InlineData(" a ")] // 1 character without the spaces around it
        [InlineData("abcdefghijklmnopqrstuvwxyz01234")] // 31 characters
        [InlineData("line\nbreak")]
        [InlineData("tab\there")]
        public async Task Create_InvalidName_ThrowsValidation(string name)
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var file = await CreateMediaFileAsync(owner.Id, ct: ct);

            var act = () => stickerService.CreateServerStickerAsync(
                new CreateServerStickerRequest { Name = name, MediaFileId = file.Id }, server.Id, owner.Id, ct);

            await act.Should().ThrowAsync<ValidationException>();
        }

        [Theory]
        [InlineData("ab")]
        [InlineData("abcdefghijklmnopqrstuvwxyz0123")] // 30 characters
        [InlineData("Owl_123")]
        [InlineData("Happy owl")]
        [InlineData("Búho feliz")]
        [InlineData("owl-party!")]
        [InlineData("Owl 😀")]
        public async Task Create_ValidName_Succeeds(string name)
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var file = await CreateMediaFileAsync(owner.Id, ct: ct);

            var sticker = await stickerService.CreateServerStickerAsync(
                new CreateServerStickerRequest { Name = name, MediaFileId = file.Id }, server.Id, owner.Id, ct);

            sticker.Name.Should().Be(name);
        }

        [Fact]
        public async Task Create_NameWithSpacesAround_IsSavedTrimmed()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var file = await CreateMediaFileAsync(owner.Id, ct: ct);

            var sticker = await stickerService.CreateServerStickerAsync(
                new CreateServerStickerRequest { Name = "  Happy owl  ", MediaFileId = file.Id }, server.Id, owner.Id, ct);

            sticker.Name.Should().Be("Happy owl");
            (await stickerService.GetServerStickersAsync(server.Id, owner.Id, ct)).Single().Name.Should().Be("Happy owl");
        }

        [Fact]
        public async Task Create_EmptyMediaFileId_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);

            var act = () => stickerService.CreateServerStickerAsync(
                new CreateServerStickerRequest { Name = "hoot", MediaFileId = Guid.Empty }, server.Id, owner.Id, ct);

            await act.Should().ThrowAsync<ValidationException>();
        }

        [Theory]
        [InlineData("hoot")]
        [InlineData("HOOT")]
        [InlineData(" Hoot ")]
        public async Task Create_NameAlreadyUsedInTheServer_Succeeds(string name)
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var first = await CreateStickerAsync(server.Id, owner.Id, "hoot", ct);

            var second = await CreateStickerAsync(server.Id, owner.Id, name, ct);

            second.Id.Should().NotBe(first.Id);
            (await stickerService.GetServerStickersAsync(server.Id, owner.Id, ct)).Should().HaveCount(2);
        }

        [Fact]
        public async Task Create_SameNameInAnotherServer_Succeeds()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var other = await helper.CreateServerAsync(owner.Id, "other", ct);
            await CreateStickerAsync(server.Id, owner.Id, "hoot", ct);

            var sticker = await CreateStickerAsync(other.Id, owner.Id, "hoot", ct);

            sticker.ChatServerId.Should().Be(other.Id);
        }

        [Fact]
        public async Task Create_NameOfADeletedSticker_Succeeds()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var deleted = await CreateStickerAsync(server.Id, owner.Id, "hoot", ct);
            await stickerService.DeleteServerStickerAsync(server.Id, deleted.Id, owner.Id, ct);

            var sticker = await CreateStickerAsync(server.Id, owner.Id, "hoot", ct);

            sticker.Id.Should().NotBe(deleted.Id);
        }

        [Fact]
        public async Task Create_MediaFileOfAnotherUser_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var other = await helper.CreateUserAsync(ct: ct);
            var file = await CreateMediaFileAsync(other.Id, ct: ct);

            var act = () => stickerService.CreateServerStickerAsync(
                new CreateServerStickerRequest { Name = "hoot", MediaFileId = file.Id }, server.Id, owner.Id, ct);

            (await act.Should().ThrowAsync<ValidationException>())
                .Which.Errors.Should().ContainSingle(x => x.PropertyName == "MediaFileId");
        }

        [Fact]
        public async Task Create_MediaFileThatDoesNotExist_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);

            var act = () => stickerService.CreateServerStickerAsync(
                new CreateServerStickerRequest { Name = "hoot", MediaFileId = Guid.NewGuid() }, server.Id, owner.Id, ct);

            await act.Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task Create_DeletedMediaFile_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var file = await CreateMediaFileAsync(owner.Id, ct: ct);
            await using (var conn = await provider.OpenConnectionAsync(ct))
            {
                await conn.ExecuteAsync(new CommandDefinition(
                    """UPDATE "HootOut"."MediaFile" SET "Deleted" = true WHERE "Id" = @Id""", new { file.Id }, cancellationToken: ct));
            }

            var act = () => stickerService.CreateServerStickerAsync(
                new CreateServerStickerRequest { Name = "hoot", MediaFileId = file.Id }, server.Id, owner.Id, ct);

            await act.Should().ThrowAsync<ValidationException>();
        }

        [Theory]
        [InlineData("image/png")]
        [InlineData("image/gif")]
        [InlineData("image/webp")]
        [InlineData("image/jpeg")]
        public async Task Create_AllowedImageType_Succeeds(string contentType)
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var file = await CreateMediaFileAsync(owner.Id, contentType, ct: ct);

            var sticker = await stickerService.CreateServerStickerAsync(
                new CreateServerStickerRequest { Name = "hoot", MediaFileId = file.Id }, server.Id, owner.Id, ct);

            sticker.ContentType.Should().Be(contentType);
        }

        [Theory]
        [InlineData("image/svg+xml")]
        [InlineData("image/bmp")]
        [InlineData("text/plain")]
        [InlineData("video/mp4")]
        [InlineData("application/pdf")]
        public async Task Create_ImageTypeNotAllowed_ThrowsValidation(string contentType)
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var file = await CreateMediaFileAsync(owner.Id, contentType, ct: ct);

            var act = () => stickerService.CreateServerStickerAsync(
                new CreateServerStickerRequest { Name = "hoot", MediaFileId = file.Id }, server.Id, owner.Id, ct);

            (await act.Should().ThrowAsync<ValidationException>())
                .Which.Errors.Should().ContainSingle(x => x.PropertyName == "MediaFileId");
        }

        [Fact]
        public async Task Create_ImageOfExactly512KB_Succeeds()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var file = await CreateMediaFileAsync(owner.Id, bytesSize: ServerStickerLimits.MaxStickerBytes, ct: ct);

            var act = () => stickerService.CreateServerStickerAsync(
                new CreateServerStickerRequest { Name = "hoot", MediaFileId = file.Id }, server.Id, owner.Id, ct);

            await act.Should().NotThrowAsync();
        }

        [Fact]
        public async Task Create_ImageLargerThan512KB_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var file = await CreateMediaFileAsync(owner.Id, bytesSize: ServerStickerLimits.MaxStickerBytes + 1, ct: ct);

            var act = () => stickerService.CreateServerStickerAsync(
                new CreateServerStickerRequest { Name = "hoot", MediaFileId = file.Id }, server.Id, owner.Id, ct);

            (await act.Should().ThrowAsync<ValidationException>())
                .Which.Errors.Should().ContainSingle(x => x.PropertyName == "MediaFileId");
        }

        [Fact]
        public async Task Create_ServerWith20Stickers_ThrowsValidation_UntilOneIsDeleted()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var file = await CreateMediaFileAsync(owner.Id, ct: ct);
            var created = new List<ServerStickerDto>();
            for (var i = 0; i < ServerStickerLimits.MaxStickersPerServer; i++)
            {
                created.Add(await stickerService.CreateServerStickerAsync(
                    new CreateServerStickerRequest { Name = $"sticker_{i}", MediaFileId = file.Id }, server.Id, owner.Id, ct));
            }

            var act = () => stickerService.CreateServerStickerAsync(
                new CreateServerStickerRequest { Name = "one_more", MediaFileId = file.Id }, server.Id, owner.Id, ct);
            (await act.Should().ThrowAsync<ValidationException>())
                .Which.Errors.Should().ContainSingle(x => x.PropertyName == "Stickers");

            // The limit is per server
            var other = await helper.CreateServerAsync(owner.Id, "other", ct);
            await CreateStickerAsync(other.Id, owner.Id, "one_more", ct);

            await stickerService.DeleteServerStickerAsync(server.Id, created[0].Id, owner.Id, ct);
            await act.Should().NotThrowAsync();
            (await stickerService.GetServerStickersAsync(server.Id, owner.Id, ct)).Should().HaveCount(ServerStickerLimits.MaxStickersPerServer);
        }

        #endregion

        #region Get

        [Fact]
        public async Task GetServerStickers_MemberWithoutPermissions_ReturnsOldestFirst()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var member = await JoinAsync(server.Id, owner.Id, ct);
            await helper.RemoveAllPermissionsAsync(server.Id, owner.Id, member.Id, ct);
            var first = await CreateStickerAsync(server.Id, owner.Id, "first", ct);
            var second = await CreateStickerAsync(server.Id, owner.Id, "second", ct);
            var third = await CreateStickerAsync(server.Id, owner.Id, "third", ct);

            var stickers = (await stickerService.GetServerStickersAsync(server.Id, member.Id, ct)).ToList();

            stickers.Select(x => x.Id).Should().Equal(first.Id, second.Id, third.Id);
            stickers.Should().OnlyContain(x => !string.IsNullOrEmpty(x.Url) && x.ContentType == "image/png");
        }

        [Fact]
        public async Task GetServerStickers_LeavesOutDeletedStickersAndOtherServers()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var other = await helper.CreateServerAsync(owner.Id, "other", ct);
            var kept = await CreateStickerAsync(server.Id, owner.Id, "kept", ct);
            var deleted = await CreateStickerAsync(server.Id, owner.Id, "deleted", ct);
            await CreateStickerAsync(other.Id, owner.Id, "other_server", ct);
            await stickerService.DeleteServerStickerAsync(server.Id, deleted.Id, owner.Id, ct);

            var stickers = await stickerService.GetServerStickersAsync(server.Id, owner.Id, ct);

            stickers.Should().ContainSingle().Which.Id.Should().Be(kept.Id);
        }

        [Fact]
        public async Task GetServerStickers_NonMember_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            await CreateStickerAsync(server.Id, owner.Id, "hoot", ct);
            var stranger = await helper.CreateUserAsync(ct: ct);

            var act = () => stickerService.GetServerStickersAsync(server.Id, stranger.Id, ct);

            await act.Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task GetServerStickers_ServerWithoutStickers_ReturnsEmpty()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);

            (await stickerService.GetServerStickersAsync(server.Id, owner.Id, ct)).Should().BeEmpty();
        }

        #endregion

        #region Update

        [Fact]
        public async Task Update_Renames_AndKeepsTheImage()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var sticker = await CreateStickerAsync(server.Id, owner.Id, "hoot", ct);

            var updated = await stickerService.UpdateServerStickerAsync(
                new UpdateServerStickerRequest { Name = "big_hoot" }, server.Id, sticker.Id, owner.Id, ct);

            updated.Id.Should().Be(sticker.Id);
            updated.Name.Should().Be("big_hoot");
            updated.MediaFileId.Should().Be(sticker.MediaFileId);
            updated.Url.Should().NotBeEmpty();
            updated.ModifiedAt.Should().BeAfter(sticker.ModifiedAt);
            (await stickerService.GetServerStickersAsync(server.Id, owner.Id, ct)).Single().Name.Should().Be("big_hoot");
        }

        [Fact]
        public async Task Update_ChangeOnlyTheCaseOfItsOwnName_Succeeds()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var sticker = await CreateStickerAsync(server.Id, owner.Id, "hoot", ct);

            var updated = await stickerService.UpdateServerStickerAsync(
                new UpdateServerStickerRequest { Name = "HOOT" }, server.Id, sticker.Id, owner.Id, ct);

            updated.Name.Should().Be("HOOT");
        }

        [Fact]
        public async Task Update_NameOfAnotherSticker_Succeeds()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            await CreateStickerAsync(server.Id, owner.Id, "taken", ct);
            var sticker = await CreateStickerAsync(server.Id, owner.Id, "hoot", ct);

            var updated = await stickerService.UpdateServerStickerAsync(
                new UpdateServerStickerRequest { Name = " Taken " }, server.Id, sticker.Id, owner.Id, ct);

            updated.Name.Should().Be("Taken");
            (await stickerService.GetServerStickersAsync(server.Id, owner.Id, ct)).Select(x => x.Name).Should().Equal("taken", "Taken");
        }

        [Fact]
        public async Task Update_InvalidName_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var sticker = await CreateStickerAsync(server.Id, owner.Id, "hoot", ct);

            var act = () => stickerService.UpdateServerStickerAsync(
                new UpdateServerStickerRequest { Name = "x" }, server.Id, sticker.Id, owner.Id, ct);

            await act.Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task Update_MemberWithoutPermission_ThrowsForbidden()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var member = await JoinAsync(server.Id, owner.Id, ct);
            var sticker = await CreateStickerAsync(server.Id, owner.Id, "hoot", ct);

            var act = () => stickerService.UpdateServerStickerAsync(
                new UpdateServerStickerRequest { Name = "renamed" }, server.Id, sticker.Id, member.Id, ct);

            await act.Should().ThrowAsync<ForbiddenException>();
        }

        [Fact]
        public async Task Update_StickerOfAnotherServer_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var other = await helper.CreateServerAsync(owner.Id, "other", ct);
            var sticker = await CreateStickerAsync(other.Id, owner.Id, "hoot", ct);

            var act = () => stickerService.UpdateServerStickerAsync(
                new UpdateServerStickerRequest { Name = "renamed" }, server.Id, sticker.Id, owner.Id, ct);

            await act.Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task Update_DeletedSticker_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var sticker = await CreateStickerAsync(server.Id, owner.Id, "hoot", ct);
            await stickerService.DeleteServerStickerAsync(server.Id, sticker.Id, owner.Id, ct);

            var act = () => stickerService.UpdateServerStickerAsync(
                new UpdateServerStickerRequest { Name = "renamed" }, server.Id, sticker.Id, owner.Id, ct);

            await act.Should().ThrowAsync<ValidationException>();
        }

        #endregion

        #region Delete

        [Fact]
        public async Task Delete_MemberWithManageStickers_Removes()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var member = await JoinAsync(server.Id, owner.Id, ct);
            await helper.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, ServerPermissionType.ManageStickers);
            var sticker = await CreateStickerAsync(server.Id, owner.Id, "hoot", ct);

            await stickerService.DeleteServerStickerAsync(server.Id, sticker.Id, member.Id, ct);

            (await stickerService.GetServerStickersAsync(server.Id, owner.Id, ct)).Should().BeEmpty();
        }

        [Fact]
        public async Task Delete_MemberWithoutPermission_ThrowsForbidden()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var member = await JoinAsync(server.Id, owner.Id, ct);
            var sticker = await CreateStickerAsync(server.Id, owner.Id, "hoot", ct);

            var act = () => stickerService.DeleteServerStickerAsync(server.Id, sticker.Id, member.Id, ct);

            await act.Should().ThrowAsync<ForbiddenException>();
            (await stickerService.GetServerStickersAsync(server.Id, owner.Id, ct)).Should().ContainSingle();
        }

        [Fact]
        public async Task Delete_StickerOfAnotherServer_ThrowsValidation_AndKeepsIt()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var other = await helper.CreateServerAsync(owner.Id, "other", ct);
            var sticker = await CreateStickerAsync(other.Id, owner.Id, "hoot", ct);

            var act = () => stickerService.DeleteServerStickerAsync(server.Id, sticker.Id, owner.Id, ct);

            await act.Should().ThrowAsync<ValidationException>();
            (await stickerService.GetServerStickersAsync(other.Id, owner.Id, ct)).Should().ContainSingle();
        }

        [Fact]
        public async Task Delete_Twice_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var sticker = await CreateStickerAsync(server.Id, owner.Id, "hoot", ct);
            await stickerService.DeleteServerStickerAsync(server.Id, sticker.Id, owner.Id, ct);

            var act = () => stickerService.DeleteServerStickerAsync(server.Id, sticker.Id, owner.Id, ct);

            await act.Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task Delete_KeepsTheRowSoftDeleted()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var sticker = await CreateStickerAsync(server.Id, owner.Id, "hoot", ct);

            await stickerService.DeleteServerStickerAsync(server.Id, sticker.Id, owner.Id, ct);

            await using var conn = await provider.OpenConnectionAsync(ct);
            var deleted = await conn.ExecuteScalarAsync<bool>(new CommandDefinition(
                """SELECT "Deleted" FROM "HootOut"."ServerSticker" WHERE "Id" = @Id""", new { sticker.Id }, cancellationToken: ct));
            deleted.Should().BeTrue();
        }

        #endregion

        #region Permission

        [Fact]
        public async Task ManageStickers_OwnerHasIt_AndMemberRoleDoesNot()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var member = await JoinAsync(server.Id, owner.Id, ct);

            (await helper.GetUserPermissionsAsync(server.Id, owner.Id, ct)).Should().Contain(ServerPermissionType.ManageStickers);
            (await helper.GetUserPermissionsAsync(server.Id, member.Id, ct)).Should().NotContain(ServerPermissionType.ManageStickers);
        }

        #endregion

        #region Helpers

        private async Task<(UserDto Owner, ChatServerDto Server)> CreateServerAsync(CancellationToken ct)
        {
            var owner = await helper.CreateUserAsync(ct: ct);
            var server = await helper.CreateServerAsync(owner.Id, ct: ct);
            return (owner, server);
        }

        private async Task<UserDto> JoinAsync(Guid serverId, Guid ownerId, CancellationToken ct)
        {
            var user = await helper.CreateUserAsync(ct: ct);
            await helper.JoinServerAsync(serverId, ownerId, user, ct);
            return user;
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

        private async Task<ServerStickerDto> CreateStickerAsync(Guid serverId, Guid userId, string name, CancellationToken ct)
        {
            var file = await CreateMediaFileAsync(userId, ct: ct);
            return await stickerService.CreateServerStickerAsync(
                new CreateServerStickerRequest { Name = name, MediaFileId = file.Id }, serverId, userId, ct);
        }

        #endregion
    }
}
