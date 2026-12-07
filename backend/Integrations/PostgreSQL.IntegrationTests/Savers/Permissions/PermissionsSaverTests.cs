using Autofac;
using Dapper;
using FluentAssertions;
using HootOut.ChatServers.Entities;
using HootOut.CommonDomain.DefaultValues;
using HootOut.CommonDomain.Persistence;
using HootOut.CommonIntegrationTests.PostgreSQL;
using HootOut.CommonIntegrationTests.S3;
using HootOut.Contracts.Common.Saver;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Infraestructure.DI;
using HootOut.Permissions.Entities;
using HootOut.Users.Entities;

namespace HootOut.PostgreSQL.IntegrationTests.Savers.Permissions
{
    /// <summary>ServerRoleSaver, RoleMemberSaver and PermissionsSaver against a real PostgreSQL.</summary>
    [Collection("IntegrationTests")]
    public class PermissionsSaversTests : IClassFixture<PostgresTestContainer>, IClassFixture<TestS3Container>, IAsyncLifetime
    {
        private readonly IContainer container;
        private readonly ClearAllTables clearTables;
        private readonly IPersistenceProvider provider;

        private readonly ISaver<ServerRole> roleSaver;
        private readonly ISaver<MemberRole> memberRoleSaver;
        private readonly ISaver<RolePermission> permissionSaver;
        private readonly ISaver<ServerMember> memberSaver;
        private readonly ISaver<ChatServer> serverSaver;
        private readonly ISaver<UserInfo> userSaver;

        public PermissionsSaversTests(PostgresTestContainer postgresContainer)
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

        #region ServerRoleSaver

        [Fact]
        public async Task ServerRoleSaver_Save_InsertsEveryColumn()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _) = await CreateServerAsync(ct);
            var role = NewRole(server.Id, "Moderators", ServerRoleType.Custom);

            await roleSaver.SaveAsync(role, ct);

            var row = await GetRoleRowAsync(role.Id, ct);
            row.Should().NotBeNull();
            row!.Name.Should().Be("Moderators");
            row.ChatServerId.Should().Be(server.Id);
            row.Type.Should().Be((short)ServerRoleType.Custom);
            row.Deleted.Should().BeFalse();
        }

        [Fact]
        public async Task ServerRoleSaver_SaveExisting_OnlyUpdatesNameAndModifiedAt()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _) = await CreateServerAsync(ct);
            var (otherServer, _) = await CreateServerAsync(ct);
            var role = NewRole(server.Id, "Moderators", ServerRoleType.Custom);
            await roleSaver.SaveAsync(role, ct);

            // A saved role cannot change its server or type through the saver
            role.Name = "Mods";
            role.ChatServerId = otherServer.Id;
            role.Type = ServerRoleType.Admin;
            role.ModifiedAt = DateTime.UtcNow.AddMinutes(1);
            await roleSaver.SaveAsync(role, ct);

            var row = await GetRoleRowAsync(role.Id, ct);
            row!.Name.Should().Be("Mods");
            row.ChatServerId.Should().Be(server.Id);
            row.Type.Should().Be((short)ServerRoleType.Custom);
        }

        [Fact]
        public async Task ServerRoleSaver_Delete_IsSoftDelete()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _) = await CreateServerAsync(ct);
            var role = NewRole(server.Id, "Moderators", ServerRoleType.Custom);
            await roleSaver.SaveAsync(role, ct);

            await roleSaver.DeleteAsync(role, ct);

            (await GetRoleRowAsync(role.Id, ct))!.Deleted.Should().BeTrue();
        }

        [Fact]
        public async Task ServerRoleSaver_SaveInsideTransaction_RollbackLeavesNothing()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _) = await CreateServerAsync(ct);
            var role = NewRole(server.Id, "Moderators", ServerRoleType.Custom);

            await using (var conn = await provider.OpenConnectionAsync(ct))
            await using (var tx = await conn.BeginTransactionAsync(ct))
            {
                await roleSaver.SaveAsync(role, tx, ct);
                await tx.RollbackAsync(ct);
            }

            (await GetRoleRowAsync(role.Id, ct)).Should().BeNull();
        }

        [Fact]
        public async Task ServerRoleSaver_UnknownServer_Throws()
        {
            var ct = TestContext.Current.CancellationToken;

            await FluentActions.Awaiting(() => roleSaver.SaveAsync(NewRole(Guid.NewGuid(), "role", ServerRoleType.Custom), ct))
                .Should().ThrowAsync<Exception>();
        }

        #endregion

        #region PermissionsSaver

        [Fact]
        public async Task PermissionsSaver_Save_InsertsThePermission_AndSavingTheSameIdAgainDoesNothing()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _) = await CreateServerAsync(ct);
            var role = NewRole(server.Id, "role", ServerRoleType.Custom);
            await roleSaver.SaveAsync(role, ct);
            var permission = Persistable.CreateNew<RolePermission>();
            permission.ServerRoleId = role.Id;
            permission.Permission = ServerPermissionType.CreateChannels;

            await permissionSaver.SaveAsync(permission, ct);
            await permissionSaver.SaveAsync(permission, ct);

            (await GetPermissionsAsync(role.Id, ct)).Should().Equal((short)ServerPermissionType.CreateChannels);
        }

        [Theory]
        [InlineData(ServerPermissionType.Undefined)]
        [InlineData((ServerPermissionType)999)]
        public async Task PermissionsSaver_InvalidPermission_IsRejectedByTheDatabase(ServerPermissionType invalid)
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _) = await CreateServerAsync(ct);
            var role = NewRole(server.Id, "role", ServerRoleType.Custom);
            await roleSaver.SaveAsync(role, ct);
            var permission = Persistable.CreateNew<RolePermission>();
            permission.ServerRoleId = role.Id;
            permission.Permission = invalid;

            await FluentActions.Awaiting(() => permissionSaver.SaveAsync(permission, ct)).Should().ThrowAsync<Exception>();
            (await GetPermissionsAsync(role.Id, ct)).Should().BeEmpty();
        }

        #endregion

        #region RoleMemberSaver

        [Fact]
        public async Task RoleMemberSaver_SaveAndDelete_SoftDeletesTheAssignment()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, ownerMember) = await CreateServerAsync(ct);
            var role = NewRole(server.Id, "role", ServerRoleType.Custom);
            await roleSaver.SaveAsync(role, ct);
            var memberRole = Persistable.CreateNew<MemberRole>();
            memberRole.ServerRoleId = role.Id;
            memberRole.ServerMemberId = ownerMember.Id;

            await memberRoleSaver.SaveAsync(memberRole, ct);
            (await GetMemberRoleDeletedAsync(memberRole.Id, ct)).Should().BeFalse();

            await memberRoleSaver.DeleteAsync(memberRole, ct);
            (await GetMemberRoleDeletedAsync(memberRole.Id, ct)).Should().BeTrue();
        }

        [Fact]
        public async Task RoleMemberSaver_UnknownMemberOrRole_Throws()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, ownerMember) = await CreateServerAsync(ct);
            var role = NewRole(server.Id, "role", ServerRoleType.Custom);
            await roleSaver.SaveAsync(role, ct);

            var unknownMember = Persistable.CreateNew<MemberRole>();
            unknownMember.ServerRoleId = role.Id;
            unknownMember.ServerMemberId = Guid.NewGuid();
            await FluentActions.Awaiting(() => memberRoleSaver.SaveAsync(unknownMember, ct)).Should().ThrowAsync<Exception>();

            var unknownRole = Persistable.CreateNew<MemberRole>();
            unknownRole.ServerRoleId = Guid.NewGuid();
            unknownRole.ServerMemberId = ownerMember.Id;
            await FluentActions.Awaiting(() => memberRoleSaver.SaveAsync(unknownRole, ct)).Should().ThrowAsync<Exception>();
        }

        #endregion

        #region Helpers

        private static ServerRole NewRole(Guid serverId, string name, ServerRoleType type)
        {
            var role = Persistable.CreateNew<ServerRole>();
            role.ChatServerId = serverId;
            role.Name = name;
            role.Type = type;
            return role;
        }

        private async Task<(ChatServer server, ServerMember ownerMember)> CreateServerAsync(CancellationToken ct)
        {
            var user = Persistable.CreateNew<UserInfo>();
            user.Username = $"user-{user.Id}";
            user.Email = $"{user.Id}@test.com";
            user.Password = "hash";
            await userSaver.SaveAsync(user, ct);

            var server = Persistable.CreateNew<ChatServer>();
            server.Name = $"server-{server.Id}";
            server.OwnerId = user.Id;
            await serverSaver.SaveAsync(server, ct);

            var member = Persistable.CreateNew<ServerMember>();
            member.ChatServerId = server.Id;
            member.UserId = user.Id;
            await memberSaver.SaveAsync(member, ct);

            return (server, member);
        }

        private sealed record RoleRow(string Name, Guid ChatServerId, short Type, bool Deleted);

        private async Task<RoleRow?> GetRoleRowAsync(Guid roleId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);
            return await conn.QuerySingleOrDefaultAsync<RoleRow>(new CommandDefinition(
                """SELECT "Name", "ChatServerId", "Type", "Deleted" FROM "HootOut"."ServerRole" WHERE "Id" = @Id""",
                new { Id = roleId }, cancellationToken: ct));
        }

        private async Task<List<short>> GetPermissionsAsync(Guid roleId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);
            return (await conn.QueryAsync<short>(new CommandDefinition(
                """SELECT "Permission" FROM "HootOut"."RolePermission" WHERE "ServerRoleId" = @Id""",
                new { Id = roleId }, cancellationToken: ct))).ToList();
        }

        private async Task<bool> GetMemberRoleDeletedAsync(Guid memberRoleId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);
            return await conn.ExecuteScalarAsync<bool>(new CommandDefinition(
                """SELECT "Deleted" FROM "HootOut"."MemberRole" WHERE "Id" = @Id""",
                new { Id = memberRoleId }, cancellationToken: ct));
        }

        #endregion
    }
}
