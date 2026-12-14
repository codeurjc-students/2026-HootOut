using Autofac;
using Dapper;
using FluentAssertions;
using HootOut.ChatServers.Entities;
using HootOut.CommonDomain.DefaultValues;
using HootOut.CommonDomain.Persistence;
using HootOut.CommonIntegrationTests.PostgreSQL;
using HootOut.CommonIntegrationTests.S3;
using HootOut.Contracts.Common;
using HootOut.Contracts.Common.Saver;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Infraestructure.DI;
using HootOut.Permissions.Entities;
using HootOut.Permissions.Repositories;
using HootOut.Users.Entities;

namespace HootOut.PostgreSQL.IntegrationTests.Repositories.Permissions
{
    [Collection("IntegrationTests")]
    public class PermissionsRepositoryTests : IClassFixture<PostgresTestContainer>, IClassFixture<TestS3Container>, IAsyncLifetime
    {
        private readonly IContainer container;
        private readonly ClearAllTables clearTables;
        private readonly IPersistenceProvider provider;

        private readonly IPermissionsRepository repository;
        private readonly ISaver<ServerRole> roleSaver;
        private readonly ISaver<MemberRole> memberRoleSaver;
        private readonly ISaver<RolePermission> permissionSaver;
        private readonly ISaver<ServerMember> memberSaver;
        private readonly ISaver<ChatServer> serverSaver;
        private readonly ISaver<UserInfo> userSaver;

        public PermissionsRepositoryTests(PostgresTestContainer postgresContainer)
        {
            var builder = new ContainerBuilder();
            new RegistrationManager().RegisterAllAssemblies(builder);
            builder.RegisterInstance(postgresContainer.postgreSQLProvider!).As<IPersistenceProvider>().SingleInstance();
            container = builder.Build();

            provider = container.Resolve<IPersistenceProvider>();
            Assert.Same(postgresContainer.postgreSQLProvider, provider);

            clearTables = container.Resolve<ClearAllTables>();
            var defaultValues = container.Resolve<IEnumerable<IDefaultValues>>().OrderBy(x => x.Priority);

            foreach (var value in defaultValues)
            {
                value.InitAsync().Wait();
            }

            repository = container.Resolve<IPermissionsRepository>();
            roleSaver = container.Resolve<ISaver<ServerRole>>();
            memberRoleSaver = container.Resolve<ISaver<MemberRole>>();
            permissionSaver = container.Resolve<ISaver<RolePermission>>();
            memberSaver = container.Resolve<ISaver<ServerMember>>();
            serverSaver = container.Resolve<ISaver<ChatServer>>();
            userSaver = container.Resolve<ISaver<UserInfo>>();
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

        #region Roles

        [Fact]
        public async Task GetServerRoleById_Existing_ReturnsMappedEntity()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, _) = await CreateServerAsync("owner", ct);
            var role = await CreateRoleAsync(server.Id, "Moderators", ServerRoleType.Custom, ct);

            var result = await repository.GetServerRoleByIdAsync(server.Id, role.Id, ct);

            result.Should().NotBeNull();
            result!.Id.Should().Be(role.Id);
            result.Name.Should().Be("Moderators");
            result.Type.Should().Be(ServerRoleType.Custom);
            result.ChatServerId.Should().Be(server.Id);
        }

        [Fact]
        public async Task GetServerRoleById_OtherServerOrDeleted_ReturnsNull()
        {
            var ct = TestContext.Current.CancellationToken;
            var (serverA, _, _) = await CreateServerAsync("owner-a", ct);
            var (serverB, _, _) = await CreateServerAsync("owner-b", ct);
            var roleA = await CreateRoleAsync(serverA.Id, "role", ServerRoleType.Custom, ct);
            var deleted = await CreateRoleAsync(serverA.Id, "deleted", ServerRoleType.Custom, ct);
            await roleSaver.DeleteAsync(deleted, ct);

            (await repository.GetServerRoleByIdAsync(serverB.Id, roleA.Id, ct)).Should().BeNull();
            (await repository.GetServerRoleByIdAsync(serverA.Id, deleted.Id, ct)).Should().BeNull();
            (await repository.GetServerRoleByIdAsync(serverA.Id, Guid.NewGuid(), ct)).Should().BeNull();
        }

        [Theory]
        [InlineData("Moderators")]
        [InlineData("moderators")]
        [InlineData("MODERATORS")]
        public async Task GetServerRoleByServerIdAndName_IgnoresCase(string name)
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, _) = await CreateServerAsync("owner", ct);
            var role = await CreateRoleAsync(server.Id, "Moderators", ServerRoleType.Custom, ct);

            var result = await repository.GetServerRoleByServerIdAndName(server.Id, name, ct);

            result.Should().NotBeNull();
            result!.Id.Should().Be(role.Id);
            result.ChatServerId.Should().Be(server.Id);
        }

        [Fact]
        public async Task GetServerRoleByServerIdAndName_OtherServerOrDeleted_ReturnsNull()
        {
            var ct = TestContext.Current.CancellationToken;
            var (serverA, _, _) = await CreateServerAsync("owner-a", ct);
            var (serverB, _, _) = await CreateServerAsync("owner-b", ct);
            await CreateRoleAsync(serverA.Id, "Moderators", ServerRoleType.Custom, ct);
            var deleted = await CreateRoleAsync(serverA.Id, "Old", ServerRoleType.Custom, ct);
            await roleSaver.DeleteAsync(deleted, ct);

            (await repository.GetServerRoleByServerIdAndName(serverB.Id, "Moderators", ct)).Should().BeNull();
            (await repository.GetServerRoleByServerIdAndName(serverA.Id, "Old", ct)).Should().BeNull();
        }

        [Fact]
        public async Task GetServerDefaultRole_ReturnsTheDefaultRoleOfTheServer()
        {
            var ct = TestContext.Current.CancellationToken;
            var (serverA, _, _) = await CreateServerAsync("owner-a", ct);
            var (serverB, _, _) = await CreateServerAsync("owner-b", ct);
            var defaultA = await CreateRoleAsync(serverA.Id, "Member", ServerRoleType.Default, ct);
            await CreateRoleAsync(serverA.Id, "Admin", ServerRoleType.Admin, ct);
            await CreateRoleAsync(serverB.Id, "Member", ServerRoleType.Default, ct);

            (await repository.GetServerDefaultRoleAsync(serverA.Id, ct))!.Id.Should().Be(defaultA.Id);
            (await repository.GetServerDefaultRoleAsync(Guid.NewGuid(), ct)).Should().BeNull();
        }

        [Fact]
        public async Task GetServerRoles_OnlyRolesOfTheServerNotDeleted_SortedByName()
        {
            var ct = TestContext.Current.CancellationToken;
            var (serverA, _, _) = await CreateServerAsync("owner-a", ct);
            var (serverB, _, _) = await CreateServerAsync("owner-b", ct);
            await CreateRoleAsync(serverA.Id, "beta", ServerRoleType.Custom, ct);
            await CreateRoleAsync(serverA.Id, "Alpha", ServerRoleType.Custom, ct);
            await CreateRoleAsync(serverA.Id, "gamma", ServerRoleType.Custom, ct);
            var deleted = await CreateRoleAsync(serverA.Id, "deleted", ServerRoleType.Custom, ct);
            await roleSaver.DeleteAsync(deleted, ct);
            await CreateRoleAsync(serverB.Id, "other", ServerRoleType.Custom, ct);

            var result = await repository.GetServerRolesAsync(new PageRequest { SortBy = "name", Descending = false }, serverA.Id, ct);

            result.Total.Should().Be(3);
            result.Items.Select(x => x.Name).Should().Equal("Alpha", "beta", "gamma");
            result.Items.Should().OnlyContain(x => x.ChatServerId == serverA.Id);
        }

        [Fact]
        public async Task GetServerRoles_WalkingAllPages_ReturnsEveryRoleOnce()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, _) = await CreateServerAsync("owner", ct);
            var expected = new List<Guid>();
            for (var i = 0; i < 7; i++)
            {
                expected.Add((await CreateRoleAsync(server.Id, $"role-{i}", ServerRoleType.Custom, ct)).Id);
            }

            var seen = new List<Guid>();
            Guid? next = null;
            do
            {
                var page = await repository.GetServerRolesAsync(new PageRequest { PageSize = 3, Next = next }, server.Id, ct);
                seen.AddRange(page.Items.Select(x => x.Id));
                next = page.Next;
            } while (next != null);

            seen.Should().BeEquivalentTo(expected);
            seen.Should().OnlyHaveUniqueItems();
        }

        [Fact]
        public async Task ServerRole_TwoRolesWithTheSameNameInTheServer_IsRejectedByTheDatabase()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, _) = await CreateServerAsync("owner", ct);
            await CreateRoleAsync(server.Id, "Moderators", ServerRoleType.Custom, ct);

            await FluentActions.Awaiting(() => CreateRoleAsync(server.Id, "moderators", ServerRoleType.Custom, ct))
                .Should().ThrowAsync<Exception>();
        }

        [Theory]
        [InlineData(ServerRoleType.Admin)]
        [InlineData(ServerRoleType.Default)]
        public async Task ServerRole_TwoSystemRolesOfTheSameTypeInTheServer_IsRejectedByTheDatabase(ServerRoleType type)
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, _) = await CreateServerAsync("owner", ct);
            await CreateRoleAsync(server.Id, "first", type, ct);

            await FluentActions.Awaiting(() => CreateRoleAsync(server.Id, "second", type, ct))
                .Should().ThrowAsync<Exception>();
        }

        #endregion

        #region Role permissions

        [Fact]
        public async Task GetRolePermissionsById_ReturnsOnlyThePermissionsOfTheRole()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, _) = await CreateServerAsync("owner", ct);
            var role = await CreateRoleAsync(server.Id, "role", ServerRoleType.Custom, ct, ServerPermissionType.CreateChannels, ServerPermissionType.AddMembers);
            await CreateRoleAsync(server.Id, "other", ServerRoleType.Custom, ct, ServerPermissionType.DeleteRoles);

            var result = await repository.GetRolePermissionsByIdAsync(role.Id, ct);

            result.Select(x => x.Permission).Should().BeEquivalentTo(new[] { ServerPermissionType.CreateChannels, ServerPermissionType.AddMembers });
        }

        [Fact]
        public async Task GetRolePermissionsById_DeletedRole_ReturnsEmpty()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, _) = await CreateServerAsync("owner", ct);
            var role = await CreateRoleAsync(server.Id, "role", ServerRoleType.Custom, ct, ServerPermissionType.CreateChannels);
            await roleSaver.DeleteAsync(role, ct);

            (await repository.GetRolePermissionsByIdAsync(role.Id, ct)).Should().BeEmpty();
        }

        [Fact]
        public async Task UpdateRolePermissions_AddsAndRemovesInOneCall()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, _) = await CreateServerAsync("owner", ct);
            var role = await CreateRoleAsync(server.Id, "role", ServerRoleType.Custom, ct, ServerPermissionType.CreateChannels, ServerPermissionType.UpdateChannels);
            var other = await CreateRoleAsync(server.Id, "other", ServerRoleType.Custom, ct, ServerPermissionType.UpdateChannels);

            await repository.UpdateRolePermissionsAsync(role.Id, [ServerPermissionType.DeleteChannels], [ServerPermissionType.UpdateChannels], ct);

            (await repository.GetRolePermissionsByIdAsync(role.Id, ct)).Select(x => x.Permission)
                .Should().BeEquivalentTo(new[] { ServerPermissionType.CreateChannels, ServerPermissionType.DeleteChannels });
            (await repository.GetRolePermissionsByIdAsync(other.Id, ct)).Select(x => x.Permission)
                .Should().Equal(ServerPermissionType.UpdateChannels);
        }

        [Fact]
        public async Task UpdateRolePermissions_InvalidPermission_RollsBackEverything()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, _) = await CreateServerAsync("owner", ct);
            var role = await CreateRoleAsync(server.Id, "role", ServerRoleType.Custom, ct, ServerPermissionType.CreateChannels);

            // 0 (Undefined) is rejected by the CHECK constraint of the table
            await FluentActions.Awaiting(() => repository.UpdateRolePermissionsAsync(role.Id, [ServerPermissionType.DeleteChannels, ServerPermissionType.Undefined], [ServerPermissionType.CreateChannels], ct))
                .Should().ThrowAsync<Exception>();

            (await repository.GetRolePermissionsByIdAsync(role.Id, ct)).Select(x => x.Permission).Should().Equal(ServerPermissionType.CreateChannels);
        }

        #endregion

        #region User permissions

        [Fact]
        public async Task GetUserPermissionsInServer_UnionOfTheRolesOfTheMember_WithoutDuplicates()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, _) = await CreateServerAsync("owner", ct);
            var (user, member) = await CreateMemberAsync(server.Id, "member", ct);
            var roleA = await CreateRoleAsync(server.Id, "a", ServerRoleType.Custom, ct, ServerPermissionType.SendMessages, ServerPermissionType.CreateChannels);
            var roleB = await CreateRoleAsync(server.Id, "b", ServerRoleType.Custom, ct, ServerPermissionType.CreateChannels, ServerPermissionType.AddMembers);
            await CreateRoleAsync(server.Id, "not assigned", ServerRoleType.Custom, ct, ServerPermissionType.DeleteRoles);
            await AssignAsync(roleA.Id, member.Id, ct);
            await AssignAsync(roleB.Id, member.Id, ct);

            var result = (await repository.GetUserPermissionsInServerAsync(server.Id, user.Id, ct)).ToList();

            result.Should().BeEquivalentTo(new[] { ServerPermissionType.SendMessages, ServerPermissionType.CreateChannels, ServerPermissionType.AddMembers });
            result.Should().OnlyHaveUniqueItems();
        }

        [Fact]
        public async Task GetUserPermissionsInServer_IgnoresDeletedRolesDeletedAssignmentsAndDeletedMembers()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, _) = await CreateServerAsync("owner", ct);
            var (user, member) = await CreateMemberAsync(server.Id, "member", ct);
            var deletedRole = await CreateRoleAsync(server.Id, "deleted role", ServerRoleType.Custom, ct, ServerPermissionType.CreateChannels);
            var removedRole = await CreateRoleAsync(server.Id, "removed", ServerRoleType.Custom, ct, ServerPermissionType.AddMembers);
            var activeRole = await CreateRoleAsync(server.Id, "active", ServerRoleType.Custom, ct, ServerPermissionType.SendMessages);
            await AssignAsync(deletedRole.Id, member.Id, ct);
            var removed = await AssignAsync(removedRole.Id, member.Id, ct);
            await AssignAsync(activeRole.Id, member.Id, ct);
            await roleSaver.DeleteAsync(deletedRole, ct);
            await memberRoleSaver.DeleteAsync(removed, ct);

            (await repository.GetUserPermissionsInServerAsync(server.Id, user.Id, ct)).Should().Equal(ServerPermissionType.SendMessages);

            await MarkMemberAsDeletedAsync(member.Id, ct);
            (await repository.GetUserPermissionsInServerAsync(server.Id, user.Id, ct)).Should().BeEmpty();
        }

        [Fact]
        public async Task GetUserPermissionsInServer_OnlyRolesOfThatServer()
        {
            var ct = TestContext.Current.CancellationToken;
            var (serverA, _, _) = await CreateServerAsync("owner-a", ct);
            var (serverB, _, _) = await CreateServerAsync("owner-b", ct);
            var user = await CreateUserAsync("member", ct);
            var memberA = await AddMemberAsync(serverA.Id, user.Id, ct);
            var memberB = await AddMemberAsync(serverB.Id, user.Id, ct);
            var roleA = await CreateRoleAsync(serverA.Id, "a", ServerRoleType.Custom, ct, ServerPermissionType.CreateChannels);
            var roleB = await CreateRoleAsync(serverB.Id, "b", ServerRoleType.Custom, ct, ServerPermissionType.AddMembers);
            await AssignAsync(roleA.Id, memberA.Id, ct);
            await AssignAsync(roleB.Id, memberB.Id, ct);

            (await repository.GetUserPermissionsInServerAsync(serverA.Id, user.Id, ct)).Should().Equal(ServerPermissionType.CreateChannels);
            (await repository.GetUserPermissionsInServerAsync(serverB.Id, user.Id, ct)).Should().Equal(ServerPermissionType.AddMembers);
        }

        /// <summary>
        /// Inconsistent data: the membership of the user in server B is linked to a role of server A.
        /// That role must not give permissions in B (it is not a role of B), nor in A (it is not the membership of A).
        /// </summary>
        [Fact]
        public async Task GetUserPermissionsInServer_RoleOfOtherServerLinkedToTheMember_IsIgnored()
        {
            var ct = TestContext.Current.CancellationToken;
            var (serverA, _, _) = await CreateServerAsync("owner-a", ct);
            var (serverB, _, _) = await CreateServerAsync("owner-b", ct);
            var user = await CreateUserAsync("member", ct);
            var memberB = await AddMemberAsync(serverB.Id, user.Id, ct);
            var roleA = await CreateRoleAsync(serverA.Id, "a", ServerRoleType.Custom, ct, ServerPermissionType.CreateChannels);
            await AssignAsync(roleA.Id, memberB.Id, ct);

            (await repository.GetUserPermissionsInServerAsync(serverA.Id, user.Id, ct)).Should().BeEmpty();
            (await repository.GetUserPermissionsInServerAsync(serverB.Id, user.Id, ct)).Should().BeEmpty();
        }

        #endregion

        #region Admin

        [Fact]
        public async Task IsUserAServerAdmin_MemberWithAdminRole_True()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, _) = await CreateServerAsync("owner", ct);
            var (user, member) = await CreateMemberAsync(server.Id, "member", ct);
            var admin = await CreateRoleAsync(server.Id, "Admin", ServerRoleType.Admin, ct);
            await AssignAsync(admin.Id, member.Id, ct);

            (await repository.IsUserAServerAdmin(server.Id, user.Id, ct)).Should().BeTrue();
        }

        [Fact]
        public async Task IsUserAServerAdmin_MemberWithoutAdminRole_False()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, _) = await CreateServerAsync("owner", ct);
            var (user, member) = await CreateMemberAsync(server.Id, "member", ct);
            await CreateRoleAsync(server.Id, "Admin", ServerRoleType.Admin, ct);
            var everything = await CreateRoleAsync(server.Id, "everything", ServerRoleType.Custom, ct,
                Enum.GetValues<ServerPermissionType>().Where(x => x != ServerPermissionType.Undefined).ToArray());
            await AssignAsync(everything.Id, member.Id, ct);

            (await repository.IsUserAServerAdmin(server.Id, user.Id, ct)).Should().BeFalse();
            (await repository.IsUserAServerAdmin(server.Id, Guid.NewGuid(), ct)).Should().BeFalse();
        }

        [Fact]
        public async Task IsUserAServerAdmin_AdminRoleRemoved_False()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, _) = await CreateServerAsync("owner", ct);
            var (user, member) = await CreateMemberAsync(server.Id, "member", ct);
            var admin = await CreateRoleAsync(server.Id, "Admin", ServerRoleType.Admin, ct);
            var assignment = await AssignAsync(admin.Id, member.Id, ct);

            await memberRoleSaver.DeleteAsync(assignment, ct);

            (await repository.IsUserAServerAdmin(server.Id, user.Id, ct)).Should().BeFalse();
        }

        [Fact]
        public async Task IsUserAServerAdmin_Owner_AlwaysTrue_WhileItIsAMember()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, ownerMember) = await CreateServerAsync("owner", ct);

            // Without any role
            (await repository.IsUserAServerAdmin(server.Id, owner.Id, ct)).Should().BeTrue();

            // The owner left the server
            await MarkMemberAsDeletedAsync(ownerMember.Id, ct);
            (await repository.IsUserAServerAdmin(server.Id, owner.Id, ct)).Should().BeFalse();
        }

        /// <summary>
        /// Security: the membership of the user in server B is linked to the Admin role of server A.
        /// That must not make the user Admin of B.
        /// </summary>
        [Fact]
        public async Task IsUserAServerAdmin_AdminRoleOfOtherServer_False()
        {
            var ct = TestContext.Current.CancellationToken;
            var (serverA, _, _) = await CreateServerAsync("owner-a", ct);
            var (serverB, _, _) = await CreateServerAsync("owner-b", ct);
            var user = await CreateUserAsync("member", ct);
            var memberB = await AddMemberAsync(serverB.Id, user.Id, ct);
            var adminA = await CreateRoleAsync(serverA.Id, "Admin", ServerRoleType.Admin, ct);
            await CreateRoleAsync(serverB.Id, "Admin", ServerRoleType.Admin, ct);
            await AssignAsync(adminA.Id, memberB.Id, ct);

            (await repository.IsUserAServerAdmin(serverB.Id, user.Id, ct)).Should().BeFalse();
            (await repository.IsUserAServerAdmin(serverA.Id, user.Id, ct)).Should().BeFalse();
        }

        [Fact]
        public async Task IsUserAServerAdmin_AdminOfOneServer_IsNotAdminOfAnother()
        {
            var ct = TestContext.Current.CancellationToken;
            var (serverA, _, _) = await CreateServerAsync("owner-a", ct);
            var (serverB, _, _) = await CreateServerAsync("owner-b", ct);
            var user = await CreateUserAsync("member", ct);
            var memberA = await AddMemberAsync(serverA.Id, user.Id, ct);
            await AddMemberAsync(serverB.Id, user.Id, ct);
            var adminA = await CreateRoleAsync(serverA.Id, "Admin", ServerRoleType.Admin, ct);
            await CreateRoleAsync(serverB.Id, "Admin", ServerRoleType.Admin, ct);
            await AssignAsync(adminA.Id, memberA.Id, ct);

            (await repository.IsUserAServerAdmin(serverA.Id, user.Id, ct)).Should().BeTrue();
            (await repository.IsUserAServerAdmin(serverB.Id, user.Id, ct)).Should().BeFalse();
        }

        #endregion

        #region Members

        [Fact]
        public async Task IsActiveServerMember_OnlyActiveMembersOfTheServer()
        {
            var ct = TestContext.Current.CancellationToken;
            var (serverA, _, ownerMemberA) = await CreateServerAsync("owner-a", ct);
            var (serverB, _, ownerMemberB) = await CreateServerAsync("owner-b", ct);
            var (_, left) = await CreateMemberAsync(serverA.Id, "left", ct);
            await MarkMemberAsDeletedAsync(left.Id, ct);

            (await repository.IsActiveServerMemberAsync(serverA.Id, ownerMemberA.Id, ct)).Should().BeTrue();
            (await repository.IsActiveServerMemberAsync(serverA.Id, ownerMemberB.Id, ct)).Should().BeFalse();
            (await repository.IsActiveServerMemberAsync(serverA.Id, left.Id, ct)).Should().BeFalse();
            (await repository.IsActiveServerMemberAsync(serverA.Id, Guid.NewGuid(), ct)).Should().BeFalse();
        }

        [Fact]
        public async Task IsServerOwnerMember_OnlyTheMembershipOfTheOwner()
        {
            var ct = TestContext.Current.CancellationToken;
            var (serverA, owner, ownerMemberA) = await CreateServerAsync("owner-a", ct);
            var (serverB, _, _) = await CreateServerAsync("owner-b", ct);
            var ownerMemberInB = await AddMemberAsync(serverB.Id, owner.Id, ct);
            var (_, member) = await CreateMemberAsync(serverA.Id, "member", ct);

            (await repository.IsServerOwnerMemberAsync(serverA.Id, ownerMemberA.Id, ct)).Should().BeTrue();
            (await repository.IsServerOwnerMemberAsync(serverA.Id, member.Id, ct)).Should().BeFalse();
            (await repository.IsServerOwnerMemberAsync(serverB.Id, ownerMemberInB.Id, ct)).Should().BeFalse();
            (await repository.IsServerOwnerMemberAsync(serverA.Id, ownerMemberInB.Id, ct)).Should().BeFalse();
        }

        [Fact]
        public async Task GetMemberRoleByMemberId_ActiveAssignment_ReturnsIt_DeletedReturnsNull()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, _) = await CreateServerAsync("owner", ct);
            var (_, member) = await CreateMemberAsync(server.Id, "member", ct);
            var role = await CreateRoleAsync(server.Id, "role", ServerRoleType.Custom, ct);
            var assignment = await AssignAsync(role.Id, member.Id, ct);

            var result = await repository.GetMemberRoleByMemberId(role.Id, member.Id, ct);
            result!.Id.Should().Be(assignment.Id);
            result.ServerMemberId.Should().Be(member.Id);
            result.ServerRoleId.Should().Be(role.Id);

            await memberRoleSaver.DeleteAsync(assignment, ct);
            (await repository.GetMemberRoleByMemberId(role.Id, member.Id, ct)).Should().BeNull();
        }

        [Fact]
        public async Task RemoveMemberFromAllRoles_RemovesEveryRoleOfThatMemberOnly()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, ownerMember) = await CreateServerAsync("owner", ct);
            var (kickedUser, kicked) = await CreateMemberAsync(server.Id, "kicked", ct);
            var (otherUser, other) = await CreateMemberAsync(server.Id, "other", ct);
            var defaultRole = await CreateRoleAsync(server.Id, "Member", ServerRoleType.Default, ct, ServerPermissionType.SendMessages);
            var customRole = await CreateRoleAsync(server.Id, "custom", ServerRoleType.Custom, ct, ServerPermissionType.CreateChannels);
            await AssignAsync(defaultRole.Id, kicked.Id, ct);
            await AssignAsync(customRole.Id, kicked.Id, ct);
            await AssignAsync(defaultRole.Id, other.Id, ct);
            await AssignAsync(customRole.Id, ownerMember.Id, ct);

            await using (var conn = await provider.OpenConnectionAsync(ct))
            await using (var tx = await conn.BeginTransactionAsync(ct))
            {
                await repository.RemoveMemberFromAllRolesAsync(kicked.Id, tx, ct);
                await tx.CommitAsync(ct);
            }

            (await repository.GetMemberRoleByMemberId(defaultRole.Id, kicked.Id, ct)).Should().BeNull();
            (await repository.GetMemberRoleByMemberId(customRole.Id, kicked.Id, ct)).Should().BeNull();
            (await repository.GetMemberRoleByMemberId(defaultRole.Id, other.Id, ct)).Should().NotBeNull();
            (await repository.GetMemberRoleByMemberId(customRole.Id, ownerMember.Id, ct)).Should().NotBeNull();
            (await repository.GetUserPermissionsInServerAsync(server.Id, kickedUser.Id, ct)).Should().BeEmpty();
            (await repository.GetUserPermissionsInServerAsync(server.Id, otherUser.Id, ct)).Should().BeEquivalentTo(new[] { ServerPermissionType.SendMessages });
        }

        [Fact]
        public async Task RemoveMemberFromAllRoles_RolledBack_KeepsTheRoles()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, _) = await CreateServerAsync("owner", ct);
            var (_, member) = await CreateMemberAsync(server.Id, "member", ct);
            var role = await CreateRoleAsync(server.Id, "role", ServerRoleType.Custom, ct);
            await AssignAsync(role.Id, member.Id, ct);

            await using (var conn = await provider.OpenConnectionAsync(ct))
            await using (var tx = await conn.BeginTransactionAsync(ct))
            {
                await repository.RemoveMemberFromAllRolesAsync(member.Id, tx, ct);
                await tx.RollbackAsync(ct);
            }

            (await repository.GetMemberRoleByMemberId(role.Id, member.Id, ct)).Should().NotBeNull();
        }

        [Fact]
        public async Task RemoveMemberFromAllRoles_MemberWithoutRoles_DoesNothing()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, ownerMember) = await CreateServerAsync("owner", ct);
            var (_, member) = await CreateMemberAsync(server.Id, "member", ct);
            var role = await CreateRoleAsync(server.Id, "role", ServerRoleType.Custom, ct);
            await AssignAsync(role.Id, ownerMember.Id, ct);

            await using (var conn = await provider.OpenConnectionAsync(ct))
            await using (var tx = await conn.BeginTransactionAsync(ct))
            {
                await FluentActions.Awaiting(() => repository.RemoveMemberFromAllRolesAsync(member.Id, tx, ct)).Should().NotThrowAsync();
                await tx.CommitAsync(ct);
            }

            (await repository.GetMemberRoleByMemberId(role.Id, ownerMember.Id, ct)).Should().NotBeNull();
        }

        [Fact]
        public async Task MemberRole_SameMemberTwiceInTheRole_IsRejectedByTheDatabase_ButCanBeAddedAgainAfterRemoving()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, _) = await CreateServerAsync("owner", ct);
            var (_, member) = await CreateMemberAsync(server.Id, "member", ct);
            var role = await CreateRoleAsync(server.Id, "role", ServerRoleType.Custom, ct);
            var first = await AssignAsync(role.Id, member.Id, ct);

            await FluentActions.Awaiting(() => AssignAsync(role.Id, member.Id, ct)).Should().ThrowAsync<Exception>();

            await memberRoleSaver.DeleteAsync(first, ct);
            await FluentActions.Awaiting(() => AssignAsync(role.Id, member.Id, ct)).Should().NotThrowAsync();
        }

        [Fact]
        public async Task GetMembersInRole_OnlyActiveMembersOfTheRole_WithUserData()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, _) = await CreateServerAsync("owner", ct);
            var (userA, memberA) = await CreateMemberAsync(server.Id, "user-a", ct);
            var (_, removedMember) = await CreateMemberAsync(server.Id, "user-removed", ct);
            var (_, leftMember) = await CreateMemberAsync(server.Id, "user-left", ct);
            await CreateMemberAsync(server.Id, "user-not-in-role", ct);
            var role = await CreateRoleAsync(server.Id, "role", ServerRoleType.Custom, ct);
            await AssignAsync(role.Id, memberA.Id, ct);
            await memberRoleSaver.DeleteAsync(await AssignAsync(role.Id, removedMember.Id, ct), ct);
            await AssignAsync(role.Id, leftMember.Id, ct);
            await MarkMemberAsDeletedAsync(leftMember.Id, ct);

            var result = await repository.GetMembersInRoleAsync(new PageRequest(), server.Id, role.Id, ct);

            result.Total.Should().Be(1);
            result.Items.Should().ContainSingle();
            result.Items[0].ServerMemberId.Should().Be(memberA.Id);
            result.Items[0].ServerRoleId.Should().Be(role.Id);
            result.Items[0].UserId.Should().Be(userA.Id);
            result.Items[0].Username.Should().Be("user-a");
        }

        [Fact]
        public async Task GetMembersInRole_RoleOfOtherServer_ReturnsEmpty()
        {
            var ct = TestContext.Current.CancellationToken;
            var (serverA, _, ownerMemberA) = await CreateServerAsync("owner-a", ct);
            var (serverB, _, _) = await CreateServerAsync("owner-b", ct);
            var roleA = await CreateRoleAsync(serverA.Id, "role", ServerRoleType.Custom, ct);
            await AssignAsync(roleA.Id, ownerMemberA.Id, ct);

            (await repository.GetMembersInRoleAsync(new PageRequest(), serverB.Id, roleA.Id, ct)).Items.Should().BeEmpty();
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task GetMembersInRole_SortByUsername_SortsByUsername(bool descending)
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, _) = await CreateServerAsync("owner", ct);
            var role = await CreateRoleAsync(server.Id, "role", ServerRoleType.Custom, ct);
            foreach (var name in new[] { "bravo", "Alpha", "charlie" })
            {
                var (_, member) = await CreateMemberAsync(server.Id, name, ct);
                await AssignAsync(role.Id, member.Id, ct);
            }

            var result = await repository.GetMembersInRoleAsync(new PageRequest { SortBy = "username", Descending = descending }, server.Id, role.Id, ct);

            var expected = new[] { "Alpha", "bravo", "charlie" };
            result.Items.Select(x => x.Username).Should().Equal(descending ? expected.Reverse() : expected);
        }

        [Theory]
        [InlineData("name")]
        [InlineData("type")]
        [InlineData("unknown")]
        public async Task GetMembersInRoleAndNotInRole_SortByColumnOfOtherEntity_DoesNotFail(string sortBy)
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, ownerMember) = await CreateServerAsync("owner", ct);
            var role = await CreateRoleAsync(server.Id, "role", ServerRoleType.Custom, ct);
            await AssignAsync(role.Id, ownerMember.Id, ct);
            await CreateMemberAsync(server.Id, "member", ct);

            (await repository.GetMembersInRoleAsync(new PageRequest { SortBy = sortBy }, server.Id, role.Id, ct)).Items.Should().HaveCount(1);
            (await repository.GetMembersNotInRoleAsync(new PageRequest { SortBy = sortBy }, server.Id, role.Id, ct)).Items.Should().HaveCount(1);
        }

        [Fact]
        public async Task GetMembersNotInRole_ActiveMembersOfTheServerOutsideTheRole_WithSearch()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, ownerMember) = await CreateServerAsync("owner", ct);
            var (otherServer, _, _) = await CreateServerAsync("other-owner", ct);
            var role = await CreateRoleAsync(server.Id, "role", ServerRoleType.Custom, ct);
            await AssignAsync(role.Id, ownerMember.Id, ct);
            var (_, alice) = await CreateMemberAsync(server.Id, "alice", ct);
            var (_, albert) = await CreateMemberAsync(server.Id, "albert", ct);
            var (_, bob) = await CreateMemberAsync(server.Id, "bob", ct);
            var (_, left) = await CreateMemberAsync(server.Id, "alfred", ct);
            await MarkMemberAsDeletedAsync(left.Id, ct);
            await CreateMemberAsync(otherServer.Id, "alien", ct);

            var all = await repository.GetMembersNotInRoleAsync(new PageRequest(), server.Id, role.Id, ct);
            all.Items.Select(x => x.Id).Should().BeEquivalentTo(new[] { alice.Id, albert.Id, bob.Id });
            all.Total.Should().Be(3);

            var search = await repository.GetMembersNotInRoleAsync(new PageRequest { Search = "al" }, server.Id, role.Id, ct);
            search.Items.Select(x => x.Username).Should().BeEquivalentTo(new[] { "alice", "albert" });
        }

        #endregion

        #region Helpers

        private async Task<UserInfo> CreateUserAsync(string username, CancellationToken ct)
        {
            var user = Persistable.CreateNew<UserInfo>();
            user.Username = username;
            user.Email = $"{username}@test.com";
            user.Password = $"hash-{username}";
            await userSaver.SaveAsync(user, ct);
            return user;
        }

        /// <summary>Creates a server and its owner as a member (without roles: the repository does not create them).</summary>
        private async Task<(ChatServer server, UserInfo owner, ServerMember ownerMember)> CreateServerAsync(string ownerName, CancellationToken ct)
        {
            var owner = await CreateUserAsync(ownerName, ct);
            var server = Persistable.CreateNew<ChatServer>();
            server.Name = $"server-{ownerName}";
            server.OwnerId = owner.Id;
            await serverSaver.SaveAsync(server, ct);
            var member = await AddMemberAsync(server.Id, owner.Id, ct);
            return (server, owner, member);
        }

        private async Task<ServerMember> AddMemberAsync(Guid serverId, Guid userId, CancellationToken ct)
        {
            var member = Persistable.CreateNew<ServerMember>();
            member.ChatServerId = serverId;
            member.UserId = userId;
            await memberSaver.SaveAsync(member, ct);
            return member;
        }

        private async Task<(UserInfo user, ServerMember member)> CreateMemberAsync(Guid serverId, string username, CancellationToken ct)
        {
            var user = await CreateUserAsync(username, ct);
            return (user, await AddMemberAsync(serverId, user.Id, ct));
        }

        private async Task<ServerRole> CreateRoleAsync(Guid serverId, string name, ServerRoleType type, CancellationToken ct, params ServerPermissionType[] permissions)
        {
            var role = Persistable.CreateNew<ServerRole>();
            role.ChatServerId = serverId;
            role.Name = name;
            role.Type = type;
            await roleSaver.SaveAsync(role, ct);

            foreach (var permission in permissions)
            {
                var rolePermission = Persistable.CreateNew<RolePermission>();
                rolePermission.ServerRoleId = role.Id;
                rolePermission.Permission = permission;
                await permissionSaver.SaveAsync(rolePermission, ct);
            }

            return role;
        }

        private async Task<MemberRole> AssignAsync(Guid roleId, Guid serverMemberId, CancellationToken ct)
        {
            var memberRole = Persistable.CreateNew<MemberRole>();
            memberRole.ServerRoleId = roleId;
            memberRole.ServerMemberId = serverMemberId;
            await memberRoleSaver.SaveAsync(memberRole, ct);
            return memberRole;
        }

        private async Task MarkMemberAsDeletedAsync(Guid memberId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);
            await conn.ExecuteAsync(new CommandDefinition(
                """UPDATE "HootOut"."ServerMember" SET "Deleted" = true WHERE "Id" = @Id""",
                new { Id = memberId },
                cancellationToken: ct));
        }

        #endregion
    }
}
