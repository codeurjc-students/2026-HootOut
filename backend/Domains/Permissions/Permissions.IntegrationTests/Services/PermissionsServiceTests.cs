using Autofac;
using Dapper;
using FluentAssertions;
using FluentValidation;
using HootOut.CommonDomain.DefaultValues;
using HootOut.CommonDomain.Persistence;
using HootOut.CommonIntegrationTests.Permissions;
using HootOut.CommonIntegrationTests.PostgreSQL;
using HootOut.CommonIntegrationTests.S3;
using HootOut.Contracts.ChatChannels.Requests;
using HootOut.Contracts.ChatChannels.Services;
using HootOut.Contracts.ChatMessage.Services;
using HootOut.Contracts.ChatServers.Dtos;
using HootOut.Contracts.ChatServers.Requests;
using HootOut.Contracts.Common;
using HootOut.Contracts.Common.Exceptions;
using HootOut.Contracts.Common.Saver;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Contracts.Permissions.Requests;
using HootOut.Contracts.Permissions.Services;
using HootOut.Contracts.ServerEmojis.Requests;
using HootOut.Contracts.ServerEmojis.Services;
using HootOut.Contracts.ServerStickers.Requests;
using HootOut.Contracts.ServerStickers.Services;
using HootOut.Contracts.Users.Dtos;
using HootOut.MediaFiles.Entities;

namespace HootOut.Permissions.IntegrationTests.Services
{
    /// <summary>
    /// Integration tests of <see cref="IPermissionsService"/> against a real PostgreSQL:
    /// roles, role permissions, role members, permission checks and isolation between servers.
    /// </summary>
    [Collection("IntegrationTests")]
    public class PermissionsServiceTests : IClassFixture<PostgresTestContainer>, IClassFixture<TestS3Container>, IAsyncLifetime
    {
        private readonly IContainer container;
        private readonly ClearAllTables clearTables;
        private readonly IPersistenceProvider provider;

        private readonly IPermissionsService permissionsService;
        private readonly IChatChannelsService chatChannelsService;
        private readonly IChatMessageService chatMessageService;
        private readonly IServerEmojiService serverEmojiService;
        private readonly IServerStickerService serverStickerService;
        private readonly ISaver<MediaFile> mediaFileSaver;
        private readonly ServerPermissionsTestHelper helper;

        public PermissionsServiceTests(PostgresTestContainer postgresContainer)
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

            permissionsService = container.Resolve<IPermissionsService>();
            chatChannelsService = container.Resolve<IChatChannelsService>();
            chatMessageService = container.Resolve<IChatMessageService>();
            serverEmojiService = container.Resolve<IServerEmojiService>();
            serverStickerService = container.Resolve<IServerStickerService>();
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

        #region User permissions

        [Fact]
        public async Task GetUserPermissions_Owner_HasEveryPermission_WithoutUndefined()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await helper.CreateUserAsync(ct: ct);
            var server = await helper.CreateServerAsync(owner.Id, ct: ct);

            var result = await helper.GetUserPermissionsAsync(server.Id, owner.Id, ct);

            result.Should().BeEquivalentTo(ServerPermissionsTestHelper.AllPermissions);
            result.Should().NotContain(ServerPermissionType.Undefined);
        }

        [Fact]
        public async Task GetUserPermissions_NewMember_OnlySendMessages()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, member) = await CreateServerWithMemberAsync(ct);

            (await helper.GetUserPermissionsAsync(server.Id, member.Id, ct)).Should().BeEquivalentTo(new[] { ServerPermissionType.SendMessages });
            (await permissionsService.UserHasPermissionAsync(server.Id, member.Id, ServerPermissionType.SendMessages, ct)).Should().BeTrue();
            foreach (var permission in ServerPermissionsTestHelper.ManagementPermissions)
            {
                (await permissionsService.UserHasPermissionAsync(server.Id, member.Id, permission, ct)).Should().BeFalse($"a new member does not have {permission}");
            }
        }

        [Fact]
        public async Task GetUserPermissions_MemberRemovedFromDefaultRole_HasNoPermission()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);

            await helper.RemoveAllPermissionsAsync(server.Id, owner.Id, member.Id, ct);

            (await helper.GetUserPermissionsAsync(server.Id, member.Id, ct)).Should().BeEmpty();
            foreach (var permission in ServerPermissionsTestHelper.AllPermissions)
            {
                await FluentActions.Awaiting(() => permissionsService.ValidateUserHasPermissionAsync(server.Id, member.Id, permission, ct))
                    .Should().ThrowAsync<ForbiddenException>();
            }
        }

        [Fact]
        public async Task GetUserPermissions_NotAMember_HasNoPermission()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await helper.CreateUserAsync(ct: ct);
            var outsider = await helper.CreateUserAsync(ct: ct);
            var server = await helper.CreateServerAsync(owner.Id, ct: ct);

            (await helper.GetUserPermissionsAsync(server.Id, outsider.Id, ct)).Should().BeEmpty();
            (await helper.GetUserPermissionsAsync(Guid.NewGuid(), owner.Id, ct)).Should().BeEmpty();
        }

        [Fact]
        public async Task GetUserPermissions_UnionOfEveryRoleOfTheMember()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);

            await helper.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, ServerPermissionType.CreateChannels);
            await helper.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, ServerPermissionType.DeleteChannels, ServerPermissionType.CreateChannels);

            (await helper.GetUserPermissionsAsync(server.Id, member.Id, ct)).Should().BeEquivalentTo(new[]
            {
                ServerPermissionType.SendMessages,
                ServerPermissionType.CreateChannels,
                ServerPermissionType.DeleteChannels,
            });
        }

        [Fact]
        public async Task GetUserPermissions_MemberThatLeftTheServer_LosesEveryPermission_EvenAdmin()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var adminRole = await helper.GetRoleByTypeAsync(server.Id, owner.Id, ServerRoleType.Admin, ct);
            await helper.AssignRoleAsync(server.Id, owner.Id, adminRole.Id, member.Id, ct);
            (await helper.GetUserPermissionsAsync(server.Id, member.Id, ct)).Should().BeEquivalentTo(ServerPermissionsTestHelper.AllPermissions);

            await MarkMemberAsDeletedAsync(server.Id, member.Id, ct);

            (await helper.GetUserPermissionsAsync(server.Id, member.Id, ct)).Should().BeEmpty();
        }

        #endregion

        #region Isolation between servers

        /// <summary>
        /// The same user is Admin (owner) of server A and a member without permissions of server B.
        /// Being Admin in one server does not make it Admin in another one.
        /// </summary>
        [Fact]
        public async Task Permissions_AdminInOneServer_IsNotAdminInAnother()
        {
            var ct = TestContext.Current.CancellationToken;
            var user = await helper.CreateUserAsync(ct: ct);
            var ownerB = await helper.CreateUserAsync(ct: ct);
            var serverA = await helper.CreateServerAsync(user.Id, "server A", ct);
            var serverB = await helper.CreateServerAsync(ownerB.Id, "server B", ct);
            await helper.JoinServerAsync(serverB.Id, ownerB.Id, user, ct);
            await helper.RemoveAllPermissionsAsync(serverB.Id, ownerB.Id, user.Id, ct);

            (await helper.GetUserPermissionsAsync(serverA.Id, user.Id, ct)).Should().BeEquivalentTo(ServerPermissionsTestHelper.AllPermissions);
            (await helper.GetUserPermissionsAsync(serverB.Id, user.Id, ct)).Should().BeEmpty();

            await FluentActions.Awaiting(() => permissionsService.CreateServerRoleAsync(new CreateRoleRequest { Name = "nope" }, serverB.Id, user.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();
        }

        [Fact]
        public async Task Permissions_CustomRoleInOneServer_DoesNotApplyToAnother()
        {
            var ct = TestContext.Current.CancellationToken;
            var ownerA = await helper.CreateUserAsync(ct: ct);
            var ownerB = await helper.CreateUserAsync(ct: ct);
            var member = await helper.CreateUserAsync(ct: ct);
            var serverA = await helper.CreateServerAsync(ownerA.Id, "server A", ct);
            var serverB = await helper.CreateServerAsync(ownerB.Id, "server B", ct);
            await helper.JoinServerAsync(serverA.Id, ownerA.Id, member, ct);
            await helper.JoinServerAsync(serverB.Id, ownerB.Id, member, ct);

            await helper.GrantPermissionsAsync(serverA.Id, ownerA.Id, member.Id, ct, ServerPermissionsTestHelper.AllPermissions);

            (await helper.GetUserPermissionsAsync(serverA.Id, member.Id, ct)).Should().BeEquivalentTo(ServerPermissionsTestHelper.AllPermissions);
            (await helper.GetUserPermissionsAsync(serverB.Id, member.Id, ct)).Should().BeEquivalentTo(new[] { ServerPermissionType.SendMessages });
        }

        [Fact]
        public async Task Roles_OfOtherServer_CannotBeUsedThroughThisServer()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await helper.CreateUserAsync(ct: ct);
            var serverA = await helper.CreateServerAsync(owner.Id, "server A", ct);
            var serverB = await helper.CreateServerAsync(owner.Id, "server B", ct);
            var roleB = await helper.CreateRoleAsync(serverB.Id, owner.Id, [ServerPermissionType.CreateChannels], "role B", ct);
            var ownerMemberA = await helper.GetServerMemberIdAsync(serverA.Id, owner.Id, ct);

            // The owner is Admin of both servers, but the role of B is not found through A
            (await permissionsService.GetServerRoleAsync(serverA.Id, roleB.Id, owner.Id, ct)).Should().BeNull();
            await FluentActions.Awaiting(() => permissionsService.UpdateServerRoleAsync(new UpdateRoleRequest { Name = "renamed" }, serverA.Id, roleB.Id, owner.Id, ct))
                .Should().ThrowAsync<ValidationException>();
            await FluentActions.Awaiting(() => permissionsService.DeleteServerRoleAsync(serverA.Id, roleB.Id, owner.Id, ct))
                .Should().ThrowAsync<ValidationException>();
            await FluentActions.Awaiting(() => permissionsService.GetRolePermissionsAsync(serverA.Id, roleB.Id, owner.Id, ct))
                .Should().ThrowAsync<ValidationException>();
            await FluentActions.Awaiting(() => permissionsService.UpdateRolePermissionsAsync(new UpdateRolePermissionsRequest { AddPermissions = [ServerPermissionType.DeleteRoles] }, serverA.Id, roleB.Id, owner.Id, ct))
                .Should().ThrowAsync<ValidationException>();
            await FluentActions.Awaiting(() => permissionsService.AddMemberToRoleAsync(new AddMemberToRoleRequest { ServerMemberId = ownerMemberA }, serverA.Id, roleB.Id, owner.Id, ct))
                .Should().ThrowAsync<ValidationException>();

            (await permissionsService.GetServerRolesAsync(new PageRequest(), serverA.Id, owner.Id, ct)).Items.Select(x => x.Id).Should().NotContain(roleB.Id);
            (await permissionsService.GetServerRoleAsync(serverB.Id, roleB.Id, owner.Id, ct))!.Name.Should().Be("role B");
        }

        /// <summary>
        /// Security: an Admin of server A tries to add its own membership of server B (where it has no permissions)
        /// to the Admin role of A. The member does not belong to A, so it must be rejected
        /// and the user must not become Admin of B.
        /// </summary>
        [Fact]
        public async Task AddMemberToRole_MemberOfOtherServer_IsRejected_AndDoesNotGrantPermissionsInTheOtherServer()
        {
            var ct = TestContext.Current.CancellationToken;
            var attacker = await helper.CreateUserAsync(ct: ct);
            var ownerB = await helper.CreateUserAsync(ct: ct);
            var serverA = await helper.CreateServerAsync(attacker.Id, "server A", ct);
            var serverB = await helper.CreateServerAsync(ownerB.Id, "server B", ct);
            await helper.JoinServerAsync(serverB.Id, ownerB.Id, attacker, ct);
            var attackerMemberB = await helper.GetServerMemberIdAsync(serverB.Id, attacker.Id, ct);
            var adminRoleA = await helper.GetRoleByTypeAsync(serverA.Id, attacker.Id, ServerRoleType.Admin, ct);

            var act = () => permissionsService.AddMemberToRoleAsync(new AddMemberToRoleRequest { ServerMemberId = attackerMemberB }, serverA.Id, adminRoleA.Id, attacker.Id, ct);

            await act.Should().ThrowAsync<ValidationException>();
            (await helper.GetUserPermissionsAsync(serverB.Id, attacker.Id, ct)).Should().BeEquivalentTo(new[] { ServerPermissionType.SendMessages });
            await FluentActions.Awaiting(() => permissionsService.CreateServerRoleAsync(new CreateRoleRequest { Name = "hijack" }, serverB.Id, attacker.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();
        }

        [Fact]
        public async Task AddMemberToRole_CustomRoleWithMemberOfOtherServer_IsRejected()
        {
            var ct = TestContext.Current.CancellationToken;
            var ownerA = await helper.CreateUserAsync(ct: ct);
            var ownerB = await helper.CreateUserAsync(ct: ct);
            var serverA = await helper.CreateServerAsync(ownerA.Id, "server A", ct);
            var serverB = await helper.CreateServerAsync(ownerB.Id, "server B", ct);
            var ownerMemberB = await helper.GetServerMemberIdAsync(serverB.Id, ownerB.Id, ct);
            var roleA = await helper.CreateRoleAsync(serverA.Id, ownerA.Id, [ServerPermissionType.CreateChannels], ct: ct);

            await FluentActions.Awaiting(() => permissionsService.AddMemberToRoleAsync(new AddMemberToRoleRequest { ServerMemberId = ownerMemberB }, serverA.Id, roleA.Id, ownerA.Id, ct))
                .Should().ThrowAsync<ValidationException>();

            (await permissionsService.GetMembersInRoleAsync(new PageRequest(), serverA.Id, roleA.Id, ownerA.Id, ct)).Items.Should().BeEmpty();
        }

        [Fact]
        public async Task AddMemberToRole_UnknownMember_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await helper.CreateUserAsync(ct: ct);
            var server = await helper.CreateServerAsync(owner.Id, ct: ct);
            var role = await helper.CreateRoleAsync(server.Id, owner.Id, [], ct: ct);

            await FluentActions.Awaiting(() => permissionsService.AddMemberToRoleAsync(new AddMemberToRoleRequest { ServerMemberId = Guid.NewGuid() }, server.Id, role.Id, owner.Id, ct))
                .Should().ThrowAsync<ValidationException>();
        }

        #endregion

        #region Every permission separately

        public static TheoryData<ServerPermissionType> EveryPermission()
        {
            var data = new TheoryData<ServerPermissionType>();
            foreach (var permission in ServerPermissionsTestHelper.AllPermissions)
            {
                data.Add(permission);
            }
            return data;
        }

        /// <summary>
        /// A member that only has <paramref name="granted"/> (it is removed from the Member role and gets a role with
        /// just that permission) can do the action of that permission and none of the others.
        /// </summary>
        [Theory]
        [MemberData(nameof(EveryPermission))]
        public async Task EveryPermission_OnlyAllowsItsOwnAction(ServerPermissionType granted)
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            await helper.RemoveAllPermissionsAsync(server.Id, owner.Id, member.Id, ct);
            await helper.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, granted);

            (await helper.GetUserPermissionsAsync(server.Id, member.Id, ct)).Should().BeEquivalentTo(new[] { granted });

            foreach (var action in ServerPermissionsTestHelper.AllPermissions)
            {
                var run = await PrepareActionAsync(action, server, owner, member, ct);
                if (action == granted)
                {
                    await run.Should().NotThrowAsync($"the member has {granted}");
                }
                else
                {
                    (await run.Should().ThrowAsync<ForbiddenException>($"the member only has {granted}, not {action}"))
                        .Which.RequiredPermission.Should().Be(action);
                }
            }
        }

        /// <summary>A member without any permission cannot do anything, but it can still receive the messages of the server.</summary>
        [Fact]
        public async Task MemberWithoutPermissions_CannotDoAnything_ButCanReceiveMessages()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            await helper.RemoveAllPermissionsAsync(server.Id, owner.Id, member.Id, ct);

            foreach (var action in ServerPermissionsTestHelper.AllPermissions)
            {
                var run = await PrepareActionAsync(action, server, owner, member, ct);
                await run.Should().ThrowAsync<ForbiddenException>($"the member has no permission, so {action} is not allowed");
            }

            var channel = await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "general", ChatServerId = server.Id }, owner.Id, ct);
            await FluentActions.Awaiting(() => chatMessageService.ValidateUserCanReceiveMessagesInConversationAsync(channel.ChatConversationId, member.Id, ct))
                .Should().NotThrowAsync();
        }

        /// <summary>The Admin can do every action without any custom role.</summary>
        [Fact]
        public async Task Admin_CanDoEveryAction()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var adminRole = await helper.GetRoleByTypeAsync(server.Id, owner.Id, ServerRoleType.Admin, ct);
            await helper.AssignRoleAsync(server.Id, owner.Id, adminRole.Id, member.Id, ct);
            await helper.RemoveAllPermissionsAsync(server.Id, owner.Id, member.Id, ct);

            foreach (var action in ServerPermissionsTestHelper.AllPermissions)
            {
                var run = await PrepareActionAsync(action, server, owner, member, ct);
                await run.Should().NotThrowAsync($"an Admin can do {action}");
            }
        }

        #endregion

        #region Roles

        [Fact]
        public async Task CreateRole_Admin_CreatesCustomRoleWithoutPermissions()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await helper.CreateUserAsync(ct: ct);
            var server = await helper.CreateServerAsync(owner.Id, ct: ct);

            var role = await permissionsService.CreateServerRoleAsync(new CreateRoleRequest { Name = "Moderators" }, server.Id, owner.Id, ct);

            role.Id.Should().NotBeEmpty();
            role.Name.Should().Be("Moderators");
            role.Type.Should().Be(ServerRoleType.Custom);
            role.ChatServerId.Should().Be(server.Id);
            (await permissionsService.GetRolePermissionsAsync(server.Id, role.Id, owner.Id, ct)).Should().BeEmpty();
            (await permissionsService.GetServerRolesAsync(new PageRequest(), server.Id, owner.Id, ct)).Items.Should().HaveCount(3);
        }

        [Theory]
        [InlineData("Moderators")]
        [InlineData("moderators")]
        [InlineData("Admin")]
        [InlineData("member")]
        public async Task CreateRole_NameAlreadyUsedInTheServer_ThrowsValidation(string name)
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await helper.CreateUserAsync(ct: ct);
            var server = await helper.CreateServerAsync(owner.Id, ct: ct);
            await permissionsService.CreateServerRoleAsync(new CreateRoleRequest { Name = "Moderators" }, server.Id, owner.Id, ct);

            await FluentActions.Awaiting(() => permissionsService.CreateServerRoleAsync(new CreateRoleRequest { Name = name }, server.Id, owner.Id, ct))
                .Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task CreateRole_SameNameInOtherServer_Ok()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await helper.CreateUserAsync(ct: ct);
            var serverA = await helper.CreateServerAsync(owner.Id, "server A", ct);
            var serverB = await helper.CreateServerAsync(owner.Id, "server B", ct);

            await permissionsService.CreateServerRoleAsync(new CreateRoleRequest { Name = "Moderators" }, serverA.Id, owner.Id, ct);

            await FluentActions.Awaiting(() => permissionsService.CreateServerRoleAsync(new CreateRoleRequest { Name = "Moderators" }, serverB.Id, owner.Id, ct))
                .Should().NotThrowAsync();
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task CreateRole_EmptyName_ThrowsValidation(string name)
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await helper.CreateUserAsync(ct: ct);
            var server = await helper.CreateServerAsync(owner.Id, ct: ct);

            await FluentActions.Awaiting(() => permissionsService.CreateServerRoleAsync(new CreateRoleRequest { Name = name }, server.Id, owner.Id, ct))
                .Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task CreateRole_RoleOfDeletedRoleName_CanBeReused()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await helper.CreateUserAsync(ct: ct);
            var server = await helper.CreateServerAsync(owner.Id, ct: ct);
            var role = await permissionsService.CreateServerRoleAsync(new CreateRoleRequest { Name = "Moderators" }, server.Id, owner.Id, ct);
            await permissionsService.DeleteServerRoleAsync(server.Id, role.Id, owner.Id, ct);

            await FluentActions.Awaiting(() => permissionsService.CreateServerRoleAsync(new CreateRoleRequest { Name = "Moderators" }, server.Id, owner.Id, ct))
                .Should().NotThrowAsync();
        }

        [Fact]
        public async Task UpdateRole_Rename_Ok()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await helper.CreateUserAsync(ct: ct);
            var server = await helper.CreateServerAsync(owner.Id, ct: ct);
            var role = await permissionsService.CreateServerRoleAsync(new CreateRoleRequest { Name = "Moderators" }, server.Id, owner.Id, ct);

            var updated = await permissionsService.UpdateServerRoleAsync(new UpdateRoleRequest { Name = "Mods" }, server.Id, role.Id, owner.Id, ct);

            updated.Name.Should().Be("Mods");
            (await permissionsService.GetServerRoleAsync(server.Id, role.Id, owner.Id, ct))!.Name.Should().Be("Mods");
        }

        [Fact]
        public async Task UpdateRole_NameOfAnotherRole_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await helper.CreateUserAsync(ct: ct);
            var server = await helper.CreateServerAsync(owner.Id, ct: ct);
            await permissionsService.CreateServerRoleAsync(new CreateRoleRequest { Name = "Moderators" }, server.Id, owner.Id, ct);
            var role = await permissionsService.CreateServerRoleAsync(new CreateRoleRequest { Name = "Helpers" }, server.Id, owner.Id, ct);

            await FluentActions.Awaiting(() => permissionsService.UpdateServerRoleAsync(new UpdateRoleRequest { Name = "moderators" }, server.Id, role.Id, owner.Id, ct))
                .Should().ThrowAsync<ValidationException>();
            (await permissionsService.GetServerRoleAsync(server.Id, role.Id, owner.Id, ct))!.Name.Should().Be("Helpers");
        }

        [Theory]
        [InlineData(ServerRoleType.Admin)]
        [InlineData(ServerRoleType.Default)]
        public async Task UpdateAndDeleteRole_SystemRoles_ThrowValidation(ServerRoleType type)
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await helper.CreateUserAsync(ct: ct);
            var server = await helper.CreateServerAsync(owner.Id, ct: ct);
            var role = await helper.GetRoleByTypeAsync(server.Id, owner.Id, type, ct);

            await FluentActions.Awaiting(() => permissionsService.UpdateServerRoleAsync(new UpdateRoleRequest { Name = "renamed" }, server.Id, role.Id, owner.Id, ct))
                .Should().ThrowAsync<ValidationException>();
            await FluentActions.Awaiting(() => permissionsService.DeleteServerRoleAsync(server.Id, role.Id, owner.Id, ct))
                .Should().ThrowAsync<ValidationException>();

            (await permissionsService.GetServerRoleAsync(server.Id, role.Id, owner.Id, ct))!.Name.Should().Be(role.Name);
        }

        [Fact]
        public async Task DeleteRole_RemovesItFromTheServer_AndItsMembersLoseItsPermissions()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var role = await helper.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, ServerPermissionType.CreateChannels);

            await permissionsService.DeleteServerRoleAsync(server.Id, role.Id, owner.Id, ct);

            (await permissionsService.GetServerRoleAsync(server.Id, role.Id, owner.Id, ct)).Should().BeNull();
            (await permissionsService.GetServerRolesAsync(new PageRequest(), server.Id, owner.Id, ct)).Items.Select(x => x.Id).Should().NotContain(role.Id);
            (await helper.GetUserPermissionsAsync(server.Id, member.Id, ct)).Should().BeEquivalentTo(new[] { ServerPermissionType.SendMessages });
        }

        [Fact]
        public async Task DeleteRole_NotExisting_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await helper.CreateUserAsync(ct: ct);
            var server = await helper.CreateServerAsync(owner.Id, ct: ct);

            await FluentActions.Awaiting(() => permissionsService.DeleteServerRoleAsync(server.Id, Guid.NewGuid(), owner.Id, ct))
                .Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task ReadRoles_DefaultMember_ThrowsForbidden()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var role = await helper.GetRoleByTypeAsync(server.Id, owner.Id, ServerRoleType.Default, ct);

            await FluentActions.Awaiting(() => permissionsService.GetServerRolesAsync(new PageRequest(), server.Id, member.Id, ct)).Should().ThrowAsync<ForbiddenException>();
            await FluentActions.Awaiting(() => permissionsService.GetServerRoleAsync(server.Id, role.Id, member.Id, ct)).Should().ThrowAsync<ForbiddenException>();
            await FluentActions.Awaiting(() => permissionsService.GetRolePermissionsAsync(server.Id, role.Id, member.Id, ct)).Should().ThrowAsync<ForbiddenException>();
            await FluentActions.Awaiting(() => permissionsService.GetMembersInRoleAsync(new PageRequest(), server.Id, role.Id, member.Id, ct)).Should().ThrowAsync<ForbiddenException>();
            await FluentActions.Awaiting(() => permissionsService.GetMembersNotInRoleAsync(new PageRequest(), server.Id, role.Id, member.Id, ct)).Should().ThrowAsync<ForbiddenException>();
        }

        [Fact]
        public async Task ReadRoles_MemberWithModifyRoles_Ok()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            await helper.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, ServerPermissionType.ModifyRoles);
            var role = await helper.GetRoleByTypeAsync(server.Id, owner.Id, ServerRoleType.Default, ct);

            (await permissionsService.GetServerRolesAsync(new PageRequest(), server.Id, member.Id, ct)).Items.Should().HaveCount(3);
            (await permissionsService.GetServerRoleAsync(server.Id, role.Id, member.Id, ct)).Should().NotBeNull();
            (await permissionsService.GetRolePermissionsAsync(server.Id, role.Id, member.Id, ct)).Should().BeEquivalentTo(new[] { ServerPermissionType.SendMessages });
            (await permissionsService.GetMembersInRoleAsync(new PageRequest(), server.Id, role.Id, member.Id, ct)).Items.Should().HaveCount(2);
            (await permissionsService.GetMembersNotInRoleAsync(new PageRequest(), server.Id, role.Id, member.Id, ct)).Items.Should().BeEmpty();
        }

        #endregion

        #region Role permissions

        [Fact]
        public async Task GetRolePermissions_AdminRole_ReturnsEveryPermission()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await helper.CreateUserAsync(ct: ct);
            var server = await helper.CreateServerAsync(owner.Id, ct: ct);
            var adminRole = await helper.GetRoleByTypeAsync(server.Id, owner.Id, ServerRoleType.Admin, ct);

            (await permissionsService.GetRolePermissionsAsync(server.Id, adminRole.Id, owner.Id, ct)).Should().BeEquivalentTo(ServerPermissionsTestHelper.AllPermissions);
        }

        [Fact]
        public async Task UpdateRolePermissions_AddAndRemove_Ok()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await helper.CreateUserAsync(ct: ct);
            var server = await helper.CreateServerAsync(owner.Id, ct: ct);
            var role = await helper.CreateRoleAsync(server.Id, owner.Id, [ServerPermissionType.CreateChannels, ServerPermissionType.UpdateChannels], ct: ct);

            var result = await permissionsService.UpdateRolePermissionsAsync(new UpdateRolePermissionsRequest
            {
                AddPermissions = [ServerPermissionType.DeleteChannels, ServerPermissionType.CreateChannels],
                RemovePermissions = [ServerPermissionType.UpdateChannels, ServerPermissionType.AddMembers]
            }, server.Id, role.Id, owner.Id, ct);

            result.Select(x => x.Permission).Should().BeEquivalentTo(new[] { ServerPermissionType.CreateChannels, ServerPermissionType.DeleteChannels });
            (await permissionsService.GetRolePermissionsAsync(server.Id, role.Id, owner.Id, ct))
                .Should().BeEquivalentTo(new[] { ServerPermissionType.CreateChannels, ServerPermissionType.DeleteChannels });
        }

        [Fact]
        public async Task UpdateRolePermissions_AddingTheSamePermissionTwice_DoesNotDuplicateIt()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await helper.CreateUserAsync(ct: ct);
            var server = await helper.CreateServerAsync(owner.Id, ct: ct);
            var role = await helper.CreateRoleAsync(server.Id, owner.Id, [ServerPermissionType.CreateChannels], ct: ct);

            await permissionsService.UpdateRolePermissionsAsync(new UpdateRolePermissionsRequest { AddPermissions = [ServerPermissionType.CreateChannels] }, server.Id, role.Id, owner.Id, ct);

            (await permissionsService.GetRolePermissionsAsync(server.Id, role.Id, owner.Id, ct)).Should().Equal(ServerPermissionType.CreateChannels);
        }

        [Fact]
        public async Task UpdateRolePermissions_UndefinedPermission_IsIgnored()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await helper.CreateUserAsync(ct: ct);
            var server = await helper.CreateServerAsync(owner.Id, ct: ct);
            var role = await helper.CreateRoleAsync(server.Id, owner.Id, [], ct: ct);

            await FluentActions.Awaiting(() => permissionsService.UpdateRolePermissionsAsync(new UpdateRolePermissionsRequest
            {
                // 25 is not a permission (20 was free until ModifyServer took it)
                AddPermissions = [ServerPermissionType.Undefined, (ServerPermissionType)25, ServerPermissionType.CreateChannels]
            }, server.Id, role.Id, owner.Id, ct)).Should().NotThrowAsync();

            (await permissionsService.GetRolePermissionsAsync(server.Id, role.Id, owner.Id, ct)).Should().Equal(ServerPermissionType.CreateChannels);
        }

        /// <summary>ModifyServer reuses the value 20, which the CHECK of RolePermission already allowed: it can be stored in a role.</summary>
        [Fact]
        public async Task UpdateRolePermissions_ModifyServer_IsStored()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await helper.CreateUserAsync(ct: ct);
            var server = await helper.CreateServerAsync(owner.Id, ct: ct);
            var role = await helper.CreateRoleAsync(server.Id, owner.Id, [ServerPermissionType.ModifyServer], ct: ct);

            ((short)ServerPermissionType.ModifyServer).Should().Be(20);
            (await permissionsService.GetRolePermissionsAsync(server.Id, role.Id, owner.Id, ct)).Should().Equal(ServerPermissionType.ModifyServer);
        }

        [Fact]
        public async Task UpdateRolePermissions_AdminRole_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await helper.CreateUserAsync(ct: ct);
            var server = await helper.CreateServerAsync(owner.Id, ct: ct);
            var adminRole = await helper.GetRoleByTypeAsync(server.Id, owner.Id, ServerRoleType.Admin, ct);

            await FluentActions.Awaiting(() => permissionsService.UpdateRolePermissionsAsync(
                new UpdateRolePermissionsRequest { RemovePermissions = [ServerPermissionType.SendMessages] }, server.Id, adminRole.Id, owner.Id, ct))
                .Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task UpdateRolePermissions_DefaultRole_CanBeChanged()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var defaultRole = await helper.GetRoleByTypeAsync(server.Id, owner.Id, ServerRoleType.Default, ct);

            await permissionsService.UpdateRolePermissionsAsync(
                new UpdateRolePermissionsRequest { AddPermissions = [ServerPermissionType.CreateChannels] }, server.Id, defaultRole.Id, owner.Id, ct);

            (await helper.GetUserPermissionsAsync(server.Id, member.Id, ct))
                .Should().BeEquivalentTo(new[] { ServerPermissionType.SendMessages, ServerPermissionType.CreateChannels });
        }

        /// <summary>
        /// A member with ModifyRoles can only add or remove the permissions it has itself.
        /// Otherwise it could give itself (or others) more permissions than it has.
        /// </summary>
        [Fact]
        public async Task UpdateRolePermissions_ModifyRolesUser_CanOnlyAddOrRemoveItsOwnPermissions()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var ownRole = await helper.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, ServerPermissionType.ModifyRoles, ServerPermissionType.CreateChannels);
            var otherRole = await helper.CreateRoleAsync(server.Id, owner.Id, [ServerPermissionType.DeleteChannels], ct: ct);

            // Add: only CreateChannels is applied, DeleteRoles and AddMembers are filtered out
            await permissionsService.UpdateRolePermissionsAsync(new UpdateRolePermissionsRequest
            {
                AddPermissions = [ServerPermissionType.CreateChannels, ServerPermissionType.DeleteRoles, ServerPermissionType.AddMembers]
            }, server.Id, otherRole.Id, member.Id, ct);
            (await permissionsService.GetRolePermissionsAsync(server.Id, otherRole.Id, owner.Id, ct))
                .Should().BeEquivalentTo(new[] { ServerPermissionType.DeleteChannels, ServerPermissionType.CreateChannels });

            // Remove: DeleteChannels is not a permission of the member, so it is kept
            await permissionsService.UpdateRolePermissionsAsync(new UpdateRolePermissionsRequest
            {
                RemovePermissions = [ServerPermissionType.DeleteChannels, ServerPermissionType.CreateChannels]
            }, server.Id, otherRole.Id, member.Id, ct);
            (await permissionsService.GetRolePermissionsAsync(server.Id, otherRole.Id, owner.Id, ct))
                .Should().BeEquivalentTo(new[] { ServerPermissionType.DeleteChannels });

            // The member cannot escalate its own role either
            await permissionsService.UpdateRolePermissionsAsync(new UpdateRolePermissionsRequest
            {
                AddPermissions = ServerPermissionsTestHelper.AllPermissions
            }, server.Id, ownRole.Id, member.Id, ct);
            (await helper.GetUserPermissionsAsync(server.Id, member.Id, ct))
                .Should().BeEquivalentTo(new[] { ServerPermissionType.SendMessages, ServerPermissionType.ModifyRoles, ServerPermissionType.CreateChannels });
        }

        #endregion

        #region Role members

        [Fact]
        public async Task AddMemberToRole_GivesThePermissionsOfTheRole()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var role = await helper.CreateRoleAsync(server.Id, owner.Id, [ServerPermissionType.AddMembers], ct: ct);
            var memberId = await helper.GetServerMemberIdAsync(server.Id, member.Id, ct);

            var memberRole = await permissionsService.AddMemberToRoleAsync(new AddMemberToRoleRequest { ServerMemberId = memberId }, server.Id, role.Id, owner.Id, ct);

            memberRole.ServerMemberId.Should().Be(memberId);
            memberRole.ServerRoleId.Should().Be(role.Id);
            (await permissionsService.UserHasPermissionAsync(server.Id, member.Id, ServerPermissionType.AddMembers, ct)).Should().BeTrue();

            var members = await permissionsService.GetMembersInRoleAsync(new PageRequest(), server.Id, role.Id, owner.Id, ct);
            members.Items.Should().ContainSingle();
            members.Items[0].ServerMemberId.Should().Be(memberId);
            members.Items[0].UserId.Should().Be(member.Id);
            members.Items[0].Username.Should().Be(member.Username);
        }

        [Fact]
        public async Task AddMemberToRole_Twice_ThrowsValidation_AndKeepsOneMembership()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var role = await helper.CreateRoleAsync(server.Id, owner.Id, [], ct: ct);
            var memberId = await helper.GetServerMemberIdAsync(server.Id, member.Id, ct);
            await permissionsService.AddMemberToRoleAsync(new AddMemberToRoleRequest { ServerMemberId = memberId }, server.Id, role.Id, owner.Id, ct);

            await FluentActions.Awaiting(() => permissionsService.AddMemberToRoleAsync(new AddMemberToRoleRequest { ServerMemberId = memberId }, server.Id, role.Id, owner.Id, ct))
                .Should().ThrowAsync<ValidationException>();

            (await permissionsService.GetMembersInRoleAsync(new PageRequest(), server.Id, role.Id, owner.Id, ct)).Items.Should().ContainSingle();
        }

        [Fact]
        public async Task AddMemberToRole_AssignRolesUser_CanAssignRolesWithPermissionsItHas()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, assigner) = await CreateServerWithMemberAsync(ct);
            var target = await helper.CreateUserAsync(ct: ct);
            await helper.JoinServerAsync(server.Id, owner.Id, target, ct);
            await helper.GrantPermissionsAsync(server.Id, owner.Id, assigner.Id, ct, ServerPermissionType.AssignRoles, ServerPermissionType.CreateChannels);
            var role = await helper.CreateRoleAsync(server.Id, owner.Id, [ServerPermissionType.CreateChannels], ct: ct);

            await helper.AssignRoleAsync(server.Id, assigner.Id, role.Id, target.Id, ct);

            (await permissionsService.UserHasPermissionAsync(server.Id, target.Id, ServerPermissionType.CreateChannels, ct)).Should().BeTrue();
        }

        /// <summary>A member with AssignRoles cannot assign a role with permissions it does not have (no privilege escalation).</summary>
        [Fact]
        public async Task AddMemberToRole_RoleWithPermissionsTheAssignerDoesNotHave_ThrowsForbidden()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, assigner) = await CreateServerWithMemberAsync(ct);
            await helper.GrantPermissionsAsync(server.Id, owner.Id, assigner.Id, ct, ServerPermissionType.AssignRoles);
            var role = await helper.CreateRoleAsync(server.Id, owner.Id, [ServerPermissionType.DeleteChannels], ct: ct);

            // Not even to itself
            await FluentActions.Awaiting(() => helper.AssignRoleAsync(server.Id, assigner.Id, role.Id, assigner.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();

            (await permissionsService.UserHasPermissionAsync(server.Id, assigner.Id, ServerPermissionType.DeleteChannels, ct)).Should().BeFalse();
        }

        [Fact]
        public async Task AddMemberToRole_AdminRole_OnlyAnAdminCanAssignIt()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, assigner) = await CreateServerWithMemberAsync(ct);
            var target = await helper.CreateUserAsync(ct: ct);
            await helper.JoinServerAsync(server.Id, owner.Id, target, ct);
            await helper.GrantPermissionsAsync(server.Id, owner.Id, assigner.Id, ct, ServerPermissionsTestHelper.AllPermissions);
            var adminRole = await helper.GetRoleByTypeAsync(server.Id, owner.Id, ServerRoleType.Admin, ct);

            // Every permission is not the same as being Admin
            await FluentActions.Awaiting(() => helper.AssignRoleAsync(server.Id, assigner.Id, adminRole.Id, target.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();
            await FluentActions.Awaiting(() => helper.AssignRoleAsync(server.Id, assigner.Id, adminRole.Id, assigner.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();

            // The owner (Admin) can
            await helper.AssignRoleAsync(server.Id, owner.Id, adminRole.Id, target.Id, ct);
            (await helper.GetUserPermissionsAsync(server.Id, target.Id, ct)).Should().BeEquivalentTo(ServerPermissionsTestHelper.AllPermissions);
        }

        [Fact]
        public async Task RemoveMemberFromRole_LosesThePermissionsOfTheRole()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var role = await helper.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, ServerPermissionType.AddMembers);
            var memberId = await helper.GetServerMemberIdAsync(server.Id, member.Id, ct);

            await permissionsService.RemoveMemberFromRoleAsync(server.Id, role.Id, memberId, owner.Id, ct);

            (await permissionsService.UserHasPermissionAsync(server.Id, member.Id, ServerPermissionType.AddMembers, ct)).Should().BeFalse();
            (await permissionsService.GetMembersInRoleAsync(new PageRequest(), server.Id, role.Id, owner.Id, ct)).Items.Should().BeEmpty();
            (await permissionsService.GetMembersNotInRoleAsync(new PageRequest(), server.Id, role.Id, owner.Id, ct)).Items.Select(x => x.Id).Should().Contain(memberId);
        }

        [Fact]
        public async Task RemoveMemberFromRole_MemberNotInTheRole_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var role = await helper.CreateRoleAsync(server.Id, owner.Id, [], ct: ct);
            var memberId = await helper.GetServerMemberIdAsync(server.Id, member.Id, ct);

            await FluentActions.Awaiting(() => permissionsService.RemoveMemberFromRoleAsync(server.Id, role.Id, memberId, owner.Id, ct))
                .Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task RemoveMemberFromRole_AdminRole_OnlyAnAdminCanRemoveAdmins()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, assigner) = await CreateServerWithMemberAsync(ct);
            var admin = await helper.CreateUserAsync(ct: ct);
            await helper.JoinServerAsync(server.Id, owner.Id, admin, ct);
            var adminRole = await helper.GetRoleByTypeAsync(server.Id, owner.Id, ServerRoleType.Admin, ct);
            await helper.AssignRoleAsync(server.Id, owner.Id, adminRole.Id, admin.Id, ct);
            await helper.GrantPermissionsAsync(server.Id, owner.Id, assigner.Id, ct, ServerPermissionsTestHelper.AllPermissions);
            var adminMemberId = await helper.GetServerMemberIdAsync(server.Id, admin.Id, ct);

            await FluentActions.Awaiting(() => permissionsService.RemoveMemberFromRoleAsync(server.Id, adminRole.Id, adminMemberId, assigner.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();
            (await helper.GetUserPermissionsAsync(server.Id, admin.Id, ct)).Should().BeEquivalentTo(ServerPermissionsTestHelper.AllPermissions);

            await permissionsService.RemoveMemberFromRoleAsync(server.Id, adminRole.Id, adminMemberId, owner.Id, ct);
            (await helper.GetUserPermissionsAsync(server.Id, admin.Id, ct)).Should().BeEquivalentTo(new[] { ServerPermissionType.SendMessages });
        }

        /// <summary>The owner of the server is always Admin: nobody, not even another Admin, can remove it from the Admin role.</summary>
        [Fact]
        public async Task RemoveMemberFromRole_OwnerFromAdminRole_ThrowsValidation_AndOwnerKeepsBeingAdmin()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, admin) = await CreateServerWithMemberAsync(ct);
            var adminRole = await helper.GetRoleByTypeAsync(server.Id, owner.Id, ServerRoleType.Admin, ct);
            await helper.AssignRoleAsync(server.Id, owner.Id, adminRole.Id, admin.Id, ct);
            var ownerMemberId = await helper.GetServerMemberIdAsync(server.Id, owner.Id, ct);

            await FluentActions.Awaiting(() => permissionsService.RemoveMemberFromRoleAsync(server.Id, adminRole.Id, ownerMemberId, admin.Id, ct))
                .Should().ThrowAsync<ValidationException>();
            await FluentActions.Awaiting(() => permissionsService.RemoveMemberFromRoleAsync(server.Id, adminRole.Id, ownerMemberId, owner.Id, ct))
                .Should().ThrowAsync<ValidationException>();

            (await helper.GetUserPermissionsAsync(server.Id, owner.Id, ct)).Should().BeEquivalentTo(ServerPermissionsTestHelper.AllPermissions);
            (await permissionsService.GetMembersInRoleAsync(new PageRequest(), server.Id, adminRole.Id, owner.Id, ct)).Items.Select(x => x.ServerMemberId).Should().Contain(ownerMemberId);
        }

        [Theory]
        [InlineData("username", false)]
        [InlineData("username", true)]
        [InlineData("createdat", true)]
        [InlineData("name", true)]
        [InlineData("type", true)]
        [InlineData(null, true)]
        public async Task GetMembersInRole_AnySortBy_DoesNotFail_AndUsernameSortsByUsername(string? sortBy, bool descending)
        {
            var ct = TestContext.Current.CancellationToken;
            var owner = await helper.CreateUserAsync("ccc-owner", ct);
            var server = await helper.CreateServerAsync(owner.Id, ct: ct);
            await helper.JoinServerAsync(server.Id, owner.Id, await helper.CreateUserAsync("aaa-user", ct), ct);
            await helper.JoinServerAsync(server.Id, owner.Id, await helper.CreateUserAsync("bbb-user", ct), ct);
            var role = await helper.GetRoleByTypeAsync(server.Id, owner.Id, ServerRoleType.Default, ct);
            var request = new PageRequest { SortBy = sortBy, Descending = descending };

            var inRole = await permissionsService.GetMembersInRoleAsync(request, server.Id, role.Id, owner.Id, ct);
            var notInRole = await permissionsService.GetMembersNotInRoleAsync(request, server.Id, role.Id, owner.Id, ct);

            inRole.Items.Should().HaveCount(3);
            notInRole.Items.Should().BeEmpty();
            if (sortBy == "username")
            {
                var usernames = inRole.Items.Select(x => x.Username).ToList();
                if (descending) usernames.Should().BeInDescendingOrder();
                else usernames.Should().BeInAscendingOrder();
            }
        }

        [Fact]
        public async Task GetMembersNotInRole_ReturnsOnlyMembersOfTheServerOutsideTheRole()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member) = await CreateServerWithMemberAsync(ct);
            var otherOwner = await helper.CreateUserAsync(ct: ct);
            await helper.CreateServerAsync(otherOwner.Id, "other server", ct);
            var role = await helper.GrantPermissionsAsync(server.Id, owner.Id, member.Id, ct, ServerPermissionType.CreateChannels);

            var result = await permissionsService.GetMembersNotInRoleAsync(new PageRequest(), server.Id, role.Id, owner.Id, ct);

            result.Items.Select(x => x.UserId).Should().BeEquivalentTo(new[] { owner.Id });
        }

        #endregion

        #region Helpers

        private async Task<(ChatServerDto server, UserDto owner, UserDto member)> CreateServerWithMemberAsync(CancellationToken ct)
        {
            var owner = await helper.CreateUserAsync(ct: ct);
            var member = await helper.CreateUserAsync(ct: ct);
            var server = await helper.CreateServerAsync(owner.Id, ct: ct);
            await helper.JoinServerAsync(server.Id, owner.Id, member, ct);
            return (server, owner, member);
        }

        /// <summary>
        /// Prepares (as the owner) everything that the action of <paramref name="permission"/> needs and returns the action
        /// done by <paramref name="actor"/>. Each call uses new resources, so actions do not affect each other.
        /// </summary>
        private async Task<Func<Task>> PrepareActionAsync(ServerPermissionType permission, ChatServerDto server, UserDto owner, UserDto actor, CancellationToken ct)
        {
            switch (permission)
            {
                case ServerPermissionType.SendMessages:
                    {
                        var channel = await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "send", ChatServerId = server.Id }, owner.Id, ct);
                        return () => chatMessageService.ValidateUserCanSendMessagesInConversationAsync(channel.ChatConversationId, actor.Id, ct);
                    }
                case ServerPermissionType.ModifyServer:
                    return () => helper.ChatServerService.UpdateChatServerAsync(server.Id, new UpdateChatServerRequest { Name = $"renamed {Guid.NewGuid():N}"[..20] }, actor.Id, ct);
                case ServerPermissionType.AddMembers:
                    {
                        var invited = await helper.CreateUserAsync(ct: ct);
                        return () => helper.ChatServerService.InviteMemberAsync(new InviteServerMemberRequest { ChatServerId = server.Id, Username = invited.Username! }, actor.Id, ct);
                    }
                case ServerPermissionType.KickMembers:
                    {
                        // A member without any permission can be kicked by anyone with KickMembers
                        var target = await helper.CreateUserAsync(ct: ct);
                        var targetMemberId = await helper.JoinServerAsync(server.Id, owner.Id, target, ct);
                        await helper.RemoveAllPermissionsAsync(server.Id, owner.Id, target.Id, ct);
                        return () => helper.ChatServerService.KickServerMemberAsync(server.Id, targetMemberId, actor.Id, ct);
                    }
                case ServerPermissionType.CreateChannels:
                    return () => chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "created", ChatServerId = server.Id }, actor.Id, ct);
                case ServerPermissionType.UpdateChannels:
                    {
                        var channel = await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "update", ChatServerId = server.Id }, owner.Id, ct);
                        return () => chatChannelsService.UpdateChatChannelAsync(new UpdateChatChannelRequest { Id = channel.Id, Name = "updated" }, actor.Id, ct);
                    }
                case ServerPermissionType.DeleteChannels:
                    {
                        var channel = await chatChannelsService.CreateChatChannelAsync(new CreateChatChannelRequest { Name = "delete", ChatServerId = server.Id }, owner.Id, ct);
                        return () => chatChannelsService.DeleteChatChannelAsync(channel.Id, actor.Id, ct);
                    }
                case ServerPermissionType.CreateRoles:
                    return () => permissionsService.CreateServerRoleAsync(new CreateRoleRequest { Name = $"created-{Guid.NewGuid():N}" }, server.Id, actor.Id, ct);
                case ServerPermissionType.ModifyRoles:
                    {
                        var role = await helper.CreateRoleAsync(server.Id, owner.Id, [], ct: ct);
                        return () => permissionsService.UpdateServerRoleAsync(new UpdateRoleRequest { Name = $"modified-{Guid.NewGuid():N}" }, server.Id, role.Id, actor.Id, ct);
                    }
                case ServerPermissionType.AssignRoles:
                    {
                        // A role without permissions can be assigned by anyone with AssignRoles
                        var role = await helper.CreateRoleAsync(server.Id, owner.Id, [], ct: ct);
                        var memberId = await helper.GetServerMemberIdAsync(server.Id, owner.Id, ct);
                        return () => permissionsService.AddMemberToRoleAsync(new AddMemberToRoleRequest { ServerMemberId = memberId }, server.Id, role.Id, actor.Id, ct);
                    }
                case ServerPermissionType.DeleteRoles:
                    {
                        var role = await helper.CreateRoleAsync(server.Id, owner.Id, [], ct: ct);
                        return () => permissionsService.DeleteServerRoleAsync(server.Id, role.Id, actor.Id, ct);
                    }
                case ServerPermissionType.ManageEmojis:
                    {
                        var file = Persistable.CreateNew<MediaFile>();
                        file.FileName = "emoji.png";
                        file.Checksum = Guid.NewGuid().ToString("N");
                        file.ContentType = "image/png";
                        file.BytesSize = 1024;
                        file.Url = $"http://localhost/media/{file.Id}";
                        file.OwnerId = owner.Id;
                        await mediaFileSaver.SaveAsync(file, ct);
                        var emoji = await serverEmojiService.CreateServerEmojiAsync(
                            new CreateServerEmojiRequest { Name = $"emoji_{Guid.NewGuid():N}"[..32], MediaFileId = file.Id }, server.Id, owner.Id, ct);
                        return () => serverEmojiService.DeleteServerEmojiAsync(server.Id, emoji.Id, actor.Id, ct);
                    }
                case ServerPermissionType.ManageStickers:
                    {
                        var file = Persistable.CreateNew<MediaFile>();
                        file.FileName = "sticker.png";
                        file.Checksum = Guid.NewGuid().ToString("N");
                        file.ContentType = "image/png";
                        file.BytesSize = 1024;
                        file.Url = $"http://localhost/media/{file.Id}";
                        file.OwnerId = owner.Id;
                        await mediaFileSaver.SaveAsync(file, ct);
                        var sticker = await serverStickerService.CreateServerStickerAsync(
                            new CreateServerStickerRequest { Name = $"sticker {Guid.NewGuid():N}"[..30], MediaFileId = file.Id }, server.Id, owner.Id, ct);
                        return () => serverStickerService.DeleteServerStickerAsync(server.Id, sticker.Id, actor.Id, ct);
                    }
                default:
                    throw new ArgumentOutOfRangeException(nameof(permission), permission, "There is no action for this permission, add it to the test");
            }
        }

        private async Task MarkMemberAsDeletedAsync(Guid serverId, Guid userId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);
            await conn.ExecuteAsync(new CommandDefinition(
                """UPDATE "HootOut"."ServerMember" SET "Deleted" = TRUE WHERE "ChatServerId" = @ServerId AND "UserId" = @UserId""",
                new { ServerId = serverId, UserId = userId }, cancellationToken: ct));
        }

        #endregion
    }
}
