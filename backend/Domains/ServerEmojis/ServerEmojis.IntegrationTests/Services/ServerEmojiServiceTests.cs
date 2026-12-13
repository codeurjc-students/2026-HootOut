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
using HootOut.Contracts.ServerEmojis;
using HootOut.Contracts.ServerEmojis.Dtos;
using HootOut.Contracts.ServerEmojis.Requests;
using HootOut.Contracts.ServerEmojis.Services;
using HootOut.Contracts.Users.Dtos;
using HootOut.MediaFiles.Entities;
using System.Resources;

namespace HootOut.ServerEmojis.IntegrationTests.Services
{
    /// <summary>
    /// Integration tests of <see cref="IServerEmojiService"/> against a real PostgreSQL:
    /// permissions, validation of names and images, the limit per server and isolation between servers.
    /// </summary>
    [Collection("IntegrationTests")]
    public class ServerEmojiServiceTests : IClassFixture<PostgresTestContainer>, IClassFixture<TestS3Container>, IAsyncLifetime
    {
        private readonly IContainer container;
        private readonly ClearAllTables clearTables;
        private readonly IPersistenceProvider provider;
        private readonly IEnumerable<IDefaultValues> defaultValues;

        private readonly IServerEmojiService emojiService;
        private readonly ISaver<MediaFile> mediaFileSaver;
        private readonly ServerPermissionsTestHelper helper;

        public ServerEmojiServiceTests(PostgresTestContainer postgresContainer)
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

            emojiService = container.Resolve<IServerEmojiService>();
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
        public async Task Create_Owner_ReturnsEmojiWithSignedUrl()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var file = await CreateMediaFileAsync(owner.Id, ct: ct);

            var emoji = await emojiService.CreateServerEmojiAsync(
                new CreateServerEmojiRequest { Name = "owl_party", MediaFileId = file.Id }, server.Id, owner.Id, ct);

            emoji.Id.Should().NotBeEmpty();
            emoji.Name.Should().Be("owl_party");
            emoji.ChatServerId.Should().Be(server.Id);
            emoji.CreatorId.Should().Be(owner.Id);
            emoji.MediaFileId.Should().Be(file.Id);
            emoji.ContentType.Should().Be("image/png");
            emoji.FileName.Should().Be(file.FileName);
            emoji.Url.Should().Contain(file.Id.ToString());

            var list = await emojiService.GetServerEmojisAsync(server.Id, owner.Id, ct);
            list.Should().ContainSingle().Which.Id.Should().Be(emoji.Id);
        }

        [Fact]
        public async Task Create_MemberWithManageEmojisRole_Succeeds()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var member = await JoinAsync(server.Id, owner.Id, ct);
            await helper.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, ServerPermissionType.ManageEmojis);
            var file = await CreateMediaFileAsync(member.Id, ct: ct);

            var emoji = await emojiService.CreateServerEmojiAsync(
                new CreateServerEmojiRequest { Name = "hoot", MediaFileId = file.Id }, server.Id, member.Id, ct);

            emoji.CreatorId.Should().Be(member.Id);
        }

        [Fact]
        public async Task Create_MemberWithoutPermission_ThrowsForbidden()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var member = await JoinAsync(server.Id, owner.Id, ct);
            var file = await CreateMediaFileAsync(member.Id, ct: ct);

            var act = () => emojiService.CreateServerEmojiAsync(
                new CreateServerEmojiRequest { Name = "hoot", MediaFileId = file.Id }, server.Id, member.Id, ct);

            (await act.Should().ThrowAsync<ForbiddenException>())
                .Which.RequiredPermission.Should().Be(ServerPermissionType.ManageEmojis);
            (await emojiService.GetServerEmojisAsync(server.Id, owner.Id, ct)).Should().BeEmpty();
        }

        [Fact]
        public async Task Create_NonMember_ThrowsForbidden()
        {
            var ct = TestContext.Current.CancellationToken;
            var (_, server) = await CreateServerAsync(ct);
            var stranger = await helper.CreateUserAsync(ct: ct);
            var file = await CreateMediaFileAsync(stranger.Id, ct: ct);

            var act = () => emojiService.CreateServerEmojiAsync(
                new CreateServerEmojiRequest { Name = "hoot", MediaFileId = file.Id }, server.Id, stranger.Id, ct);

            await act.Should().ThrowAsync<ForbiddenException>();
        }

        [Theory]
        [InlineData("")]
        [InlineData("a")]
        [InlineData("abcdefghijklmnopqrstuvwxyz0123456")] // 33 characters
        [InlineData("with space")]
        [InlineData("with-dash")]
        [InlineData("ñandu")]
        [InlineData("emoji😀")]
        [InlineData(":owl:")]
        public async Task Create_InvalidName_ThrowsValidation(string name)
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var file = await CreateMediaFileAsync(owner.Id, ct: ct);

            var act = () => emojiService.CreateServerEmojiAsync(
                new CreateServerEmojiRequest { Name = name, MediaFileId = file.Id }, server.Id, owner.Id, ct);

            await act.Should().ThrowAsync<ValidationException>();
        }

        [Theory]
        [InlineData("ab")]
        [InlineData("abcdefghijklmnopqrstuvwxyz012345")] // 32 characters
        [InlineData("Owl_123")]
        [InlineData("__")]
        public async Task Create_ValidName_Succeeds(string name)
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var file = await CreateMediaFileAsync(owner.Id, ct: ct);

            var emoji = await emojiService.CreateServerEmojiAsync(
                new CreateServerEmojiRequest { Name = name, MediaFileId = file.Id }, server.Id, owner.Id, ct);

            emoji.Name.Should().Be(name);
        }

        [Fact]
        public async Task Create_EmptyMediaFileId_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);

            var act = () => emojiService.CreateServerEmojiAsync(
                new CreateServerEmojiRequest { Name = "hoot", MediaFileId = Guid.Empty }, server.Id, owner.Id, ct);

            await act.Should().ThrowAsync<ValidationException>();
        }

        [Theory]
        [InlineData("hoot")]
        [InlineData("HOOT")]
        [InlineData("Hoot")]
        public async Task Create_NameAlreadyUsedIgnoringCase_ThrowsValidation(string name)
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            await CreateEmojiAsync(server.Id, owner.Id, "hoot", ct);
            var file = await CreateMediaFileAsync(owner.Id, ct: ct);

            var act = () => emojiService.CreateServerEmojiAsync(
                new CreateServerEmojiRequest { Name = name, MediaFileId = file.Id }, server.Id, owner.Id, ct);

            (await act.Should().ThrowAsync<ValidationException>())
                .Which.Errors.Should().ContainSingle(x => x.PropertyName == "Name");
        }

        [Fact]
        public async Task Create_SameNameInAnotherServer_Succeeds()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var other = await helper.CreateServerAsync(owner.Id, "other", ct);
            await CreateEmojiAsync(server.Id, owner.Id, "hoot", ct);

            var emoji = await CreateEmojiAsync(other.Id, owner.Id, "hoot", ct);

            emoji.ChatServerId.Should().Be(other.Id);
        }

        [Fact]
        public async Task Create_NameOfADeletedEmoji_Succeeds()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var deleted = await CreateEmojiAsync(server.Id, owner.Id, "hoot", ct);
            await emojiService.DeleteServerEmojiAsync(server.Id, deleted.Id, owner.Id, ct);

            var emoji = await CreateEmojiAsync(server.Id, owner.Id, "hoot", ct);

            emoji.Id.Should().NotBe(deleted.Id);
        }

        [Fact]
        public async Task Create_MediaFileOfAnotherUser_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var other = await helper.CreateUserAsync(ct: ct);
            var file = await CreateMediaFileAsync(other.Id, ct: ct);

            var act = () => emojiService.CreateServerEmojiAsync(
                new CreateServerEmojiRequest { Name = "hoot", MediaFileId = file.Id }, server.Id, owner.Id, ct);

            (await act.Should().ThrowAsync<ValidationException>())
                .Which.Errors.Should().ContainSingle(x => x.PropertyName == "MediaFileId");
        }

        [Fact]
        public async Task Create_MediaFileThatDoesNotExist_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);

            var act = () => emojiService.CreateServerEmojiAsync(
                new CreateServerEmojiRequest { Name = "hoot", MediaFileId = Guid.NewGuid() }, server.Id, owner.Id, ct);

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

            var act = () => emojiService.CreateServerEmojiAsync(
                new CreateServerEmojiRequest { Name = "hoot", MediaFileId = file.Id }, server.Id, owner.Id, ct);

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

            var emoji = await emojiService.CreateServerEmojiAsync(
                new CreateServerEmojiRequest { Name = "hoot", MediaFileId = file.Id }, server.Id, owner.Id, ct);

            emoji.ContentType.Should().Be(contentType);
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

            var act = () => emojiService.CreateServerEmojiAsync(
                new CreateServerEmojiRequest { Name = "hoot", MediaFileId = file.Id }, server.Id, owner.Id, ct);

            (await act.Should().ThrowAsync<ValidationException>())
                .Which.Errors.Should().ContainSingle(x => x.PropertyName == "MediaFileId");
        }

        [Fact]
        public async Task Create_ImageOfExactly256KB_Succeeds()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var file = await CreateMediaFileAsync(owner.Id, bytesSize: ServerEmojiLimits.MaxEmojiBytes, ct: ct);

            var act = () => emojiService.CreateServerEmojiAsync(
                new CreateServerEmojiRequest { Name = "hoot", MediaFileId = file.Id }, server.Id, owner.Id, ct);

            await act.Should().NotThrowAsync();
        }

        [Fact]
        public async Task Create_ImageLargerThan256KB_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var file = await CreateMediaFileAsync(owner.Id, bytesSize: ServerEmojiLimits.MaxEmojiBytes + 1, ct: ct);

            var act = () => emojiService.CreateServerEmojiAsync(
                new CreateServerEmojiRequest { Name = "hoot", MediaFileId = file.Id }, server.Id, owner.Id, ct);

            (await act.Should().ThrowAsync<ValidationException>())
                .Which.Errors.Should().ContainSingle(x => x.PropertyName == "MediaFileId");
        }

        [Fact]
        public async Task Create_ServerWith50Emojis_ThrowsValidation_UntilOneIsDeleted()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var file = await CreateMediaFileAsync(owner.Id, ct: ct);
            var created = new List<ServerEmojiDto>();
            for (var i = 0; i < ServerEmojiLimits.MaxEmojisPerServer; i++)
            {
                created.Add(await emojiService.CreateServerEmojiAsync(
                    new CreateServerEmojiRequest { Name = $"emoji_{i}", MediaFileId = file.Id }, server.Id, owner.Id, ct));
            }

            var act = () => emojiService.CreateServerEmojiAsync(
                new CreateServerEmojiRequest { Name = "one_more", MediaFileId = file.Id }, server.Id, owner.Id, ct);
            (await act.Should().ThrowAsync<ValidationException>())
                .Which.Errors.Should().ContainSingle(x => x.PropertyName == "Emojis");

            // The limit is per server
            var other = await helper.CreateServerAsync(owner.Id, "other", ct);
            await CreateEmojiAsync(other.Id, owner.Id, "one_more", ct);

            await emojiService.DeleteServerEmojiAsync(server.Id, created[0].Id, owner.Id, ct);
            await act.Should().NotThrowAsync();
            (await emojiService.GetServerEmojisAsync(server.Id, owner.Id, ct)).Should().HaveCount(ServerEmojiLimits.MaxEmojisPerServer);
        }

        #endregion

        #region Get

        [Fact]
        public async Task GetServerEmojis_MemberWithoutPermissions_ReturnsOldestFirst()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var member = await JoinAsync(server.Id, owner.Id, ct);
            await helper.RemoveAllPermissionsAsync(server.Id, owner.Id, member.Id, ct);
            var first = await CreateEmojiAsync(server.Id, owner.Id, "first", ct);
            var second = await CreateEmojiAsync(server.Id, owner.Id, "second", ct);
            var third = await CreateEmojiAsync(server.Id, owner.Id, "third", ct);

            var emojis = (await emojiService.GetServerEmojisAsync(server.Id, member.Id, ct)).ToList();

            emojis.Select(x => x.Id).Should().Equal(first.Id, second.Id, third.Id);
            emojis.Should().OnlyContain(x => !string.IsNullOrEmpty(x.Url) && x.ContentType == "image/png");
        }

        [Fact]
        public async Task GetServerEmojis_LeavesOutDeletedEmojisAndOtherServers()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var other = await helper.CreateServerAsync(owner.Id, "other", ct);
            var kept = await CreateEmojiAsync(server.Id, owner.Id, "kept", ct);
            var deleted = await CreateEmojiAsync(server.Id, owner.Id, "deleted", ct);
            await CreateEmojiAsync(other.Id, owner.Id, "other_server", ct);
            await emojiService.DeleteServerEmojiAsync(server.Id, deleted.Id, owner.Id, ct);

            var emojis = await emojiService.GetServerEmojisAsync(server.Id, owner.Id, ct);

            emojis.Should().ContainSingle().Which.Id.Should().Be(kept.Id);
        }

        [Fact]
        public async Task GetServerEmojis_NonMember_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            await CreateEmojiAsync(server.Id, owner.Id, "hoot", ct);
            var stranger = await helper.CreateUserAsync(ct: ct);

            var act = () => emojiService.GetServerEmojisAsync(server.Id, stranger.Id, ct);

            await act.Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task GetServerEmojis_ServerWithoutEmojis_ReturnsEmpty()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);

            (await emojiService.GetServerEmojisAsync(server.Id, owner.Id, ct)).Should().BeEmpty();
        }

        #endregion

        #region Update

        [Fact]
        public async Task Update_Renames_AndKeepsTheImage()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var emoji = await CreateEmojiAsync(server.Id, owner.Id, "hoot", ct);

            var updated = await emojiService.UpdateServerEmojiAsync(
                new UpdateServerEmojiRequest { Name = "big_hoot" }, server.Id, emoji.Id, owner.Id, ct);

            updated.Id.Should().Be(emoji.Id);
            updated.Name.Should().Be("big_hoot");
            updated.MediaFileId.Should().Be(emoji.MediaFileId);
            updated.Url.Should().NotBeEmpty();
            updated.ModifiedAt.Should().BeAfter(emoji.ModifiedAt);
            (await emojiService.GetServerEmojisAsync(server.Id, owner.Id, ct)).Single().Name.Should().Be("big_hoot");
        }

        [Fact]
        public async Task Update_ChangeOnlyTheCaseOfItsOwnName_Succeeds()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var emoji = await CreateEmojiAsync(server.Id, owner.Id, "hoot", ct);

            var updated = await emojiService.UpdateServerEmojiAsync(
                new UpdateServerEmojiRequest { Name = "HOOT" }, server.Id, emoji.Id, owner.Id, ct);

            updated.Name.Should().Be("HOOT");
        }

        [Fact]
        public async Task Update_NameOfAnotherEmoji_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            await CreateEmojiAsync(server.Id, owner.Id, "taken", ct);
            var emoji = await CreateEmojiAsync(server.Id, owner.Id, "hoot", ct);

            var act = () => emojiService.UpdateServerEmojiAsync(
                new UpdateServerEmojiRequest { Name = "Taken" }, server.Id, emoji.Id, owner.Id, ct);

            await act.Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task Update_InvalidName_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var emoji = await CreateEmojiAsync(server.Id, owner.Id, "hoot", ct);

            var act = () => emojiService.UpdateServerEmojiAsync(
                new UpdateServerEmojiRequest { Name = "no spaces" }, server.Id, emoji.Id, owner.Id, ct);

            await act.Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task Update_MemberWithoutPermission_ThrowsForbidden()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var member = await JoinAsync(server.Id, owner.Id, ct);
            var emoji = await CreateEmojiAsync(server.Id, owner.Id, "hoot", ct);

            var act = () => emojiService.UpdateServerEmojiAsync(
                new UpdateServerEmojiRequest { Name = "renamed" }, server.Id, emoji.Id, member.Id, ct);

            await act.Should().ThrowAsync<ForbiddenException>();
        }

        [Fact]
        public async Task Update_EmojiOfAnotherServer_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var other = await helper.CreateServerAsync(owner.Id, "other", ct);
            var emoji = await CreateEmojiAsync(other.Id, owner.Id, "hoot", ct);

            var act = () => emojiService.UpdateServerEmojiAsync(
                new UpdateServerEmojiRequest { Name = "renamed" }, server.Id, emoji.Id, owner.Id, ct);

            await act.Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task Update_DeletedEmoji_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var emoji = await CreateEmojiAsync(server.Id, owner.Id, "hoot", ct);
            await emojiService.DeleteServerEmojiAsync(server.Id, emoji.Id, owner.Id, ct);

            var act = () => emojiService.UpdateServerEmojiAsync(
                new UpdateServerEmojiRequest { Name = "renamed" }, server.Id, emoji.Id, owner.Id, ct);

            await act.Should().ThrowAsync<ValidationException>();
        }

        #endregion

        #region Delete

        [Fact]
        public async Task Delete_MemberWithManageEmojis_Removes()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var member = await JoinAsync(server.Id, owner.Id, ct);
            await helper.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, ServerPermissionType.ManageEmojis);
            var emoji = await CreateEmojiAsync(server.Id, owner.Id, "hoot", ct);

            await emojiService.DeleteServerEmojiAsync(server.Id, emoji.Id, member.Id, ct);

            (await emojiService.GetServerEmojisAsync(server.Id, owner.Id, ct)).Should().BeEmpty();
        }

        [Fact]
        public async Task Delete_MemberWithoutPermission_ThrowsForbidden()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var member = await JoinAsync(server.Id, owner.Id, ct);
            var emoji = await CreateEmojiAsync(server.Id, owner.Id, "hoot", ct);

            var act = () => emojiService.DeleteServerEmojiAsync(server.Id, emoji.Id, member.Id, ct);

            await act.Should().ThrowAsync<ForbiddenException>();
            (await emojiService.GetServerEmojisAsync(server.Id, owner.Id, ct)).Should().ContainSingle();
        }

        [Fact]
        public async Task Delete_EmojiOfAnotherServer_ThrowsValidation_AndKeepsIt()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var other = await helper.CreateServerAsync(owner.Id, "other", ct);
            var emoji = await CreateEmojiAsync(other.Id, owner.Id, "hoot", ct);

            var act = () => emojiService.DeleteServerEmojiAsync(server.Id, emoji.Id, owner.Id, ct);

            await act.Should().ThrowAsync<ValidationException>();
            (await emojiService.GetServerEmojisAsync(other.Id, owner.Id, ct)).Should().ContainSingle();
        }

        [Fact]
        public async Task Delete_Twice_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var emoji = await CreateEmojiAsync(server.Id, owner.Id, "hoot", ct);
            await emojiService.DeleteServerEmojiAsync(server.Id, emoji.Id, owner.Id, ct);

            var act = () => emojiService.DeleteServerEmojiAsync(server.Id, emoji.Id, owner.Id, ct);

            await act.Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task Delete_KeepsTheRowSoftDeleted()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var emoji = await CreateEmojiAsync(server.Id, owner.Id, "hoot", ct);

            await emojiService.DeleteServerEmojiAsync(server.Id, emoji.Id, owner.Id, ct);

            await using var conn = await provider.OpenConnectionAsync(ct);
            var deleted = await conn.ExecuteScalarAsync<bool>(new CommandDefinition(
                """SELECT "Deleted" FROM "HootOut"."ServerEmoji" WHERE "Id" = @Id""", new { emoji.Id }, cancellationToken: ct));
            deleted.Should().BeTrue();
        }

        #endregion

        #region Permission

        [Fact]
        public async Task ManageEmojis_OwnerHasIt_AndMemberRoleDoesNot()
        {
            var ct = TestContext.Current.CancellationToken;
            var (owner, server) = await CreateServerAsync(ct);
            var member = await JoinAsync(server.Id, owner.Id, ct);

            (await helper.GetUserPermissionsAsync(server.Id, owner.Id, ct)).Should().Contain(ServerPermissionType.ManageEmojis);
            (await helper.GetUserPermissionsAsync(server.Id, member.Id, ct)).Should().NotContain(ServerPermissionType.ManageEmojis);
        }

        [Fact]
        public async Task PermissionsTable_ReplacesTheOldUnnamedCheck_EvenFromSeveralInstances_AndAcceptsManageEmojis()
        {
            var ct = TestContext.Current.CancellationToken;

            // A database created before ManageEmojis had an unnamed CHECK up to 110
            await using (var conn = await provider.OpenConnectionAsync(ct))
            {
                await conn.ExecuteAsync(new CommandDefinition(
                    """
                    ALTER TABLE "HootOut"."RolePermission" DROP CONSTRAINT IF EXISTS ck_role_permission_permission_v2;
                    ALTER TABLE "HootOut"."RolePermission" ADD CHECK ("Permission" IN (10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110));
                    """, cancellationToken: ct));
            }

            // Several instances of the API and the websockets start at the same time with the same database
            var script = new ResourceManager("HootOut.PostgreSQL.Properties.Resources", typeof(HootOut.PostgreSQL.RegistrationContainer).Assembly)
                .GetString("PermissionsTable")!;
            await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
            {
                await using var conn = await provider.OpenConnectionAsync(ct);
                await conn.ExecuteAsync(new CommandDefinition(script, cancellationToken: ct));
            }));
            // Running every script again changes nothing
            foreach (var value in defaultValues)
            {
                await value.InitAsync(ct);
            }

            await using (var conn = await provider.OpenConnectionAsync(ct))
            {
                var checks = (await conn.QueryAsync<string>(new CommandDefinition(
                    """
                    SELECT conname FROM pg_constraint
                    WHERE conrelid = '"HootOut"."RolePermission"'::regclass AND contype = 'c'
                    """, cancellationToken: ct))).ToList();
                checks.Should().Equal("ck_role_permission_permission_v2");
            }

            var (owner, server) = await CreateServerAsync(ct);
            var member = await JoinAsync(server.Id, owner.Id, ct);
            await helper.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, ServerPermissionType.ManageEmojis);
            (await helper.GetUserPermissionsAsync(server.Id, member.Id, ct)).Should().Contain(ServerPermissionType.ManageEmojis);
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
            mediaFile.FileName = $"emoji-{mediaFile.Id}.png";
            mediaFile.Checksum = Guid.NewGuid().ToString("N");
            mediaFile.ContentType = contentType;
            mediaFile.BytesSize = bytesSize;
            mediaFile.Url = $"http://localhost/media/{mediaFile.Id}";
            mediaFile.OwnerId = ownerId;
            await mediaFileSaver.SaveAsync(mediaFile, ct);
            return mediaFile;
        }

        private async Task<ServerEmojiDto> CreateEmojiAsync(Guid serverId, Guid userId, string name, CancellationToken ct)
        {
            var file = await CreateMediaFileAsync(userId, ct: ct);
            return await emojiService.CreateServerEmojiAsync(
                new CreateServerEmojiRequest { Name = name, MediaFileId = file.Id }, serverId, userId, ct);
        }

        #endregion
    }
}
