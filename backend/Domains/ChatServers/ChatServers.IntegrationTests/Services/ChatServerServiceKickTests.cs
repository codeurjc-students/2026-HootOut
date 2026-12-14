using Autofac;
using FluentAssertions;
using FluentValidation;
using HootOut.ChatServers.Repositories;
using HootOut.CommonDomain.DefaultValues;
using HootOut.CommonDomain.Persistence;
using HootOut.CommonIntegrationTests.Permissions;
using HootOut.CommonIntegrationTests.PostgreSQL;
using HootOut.CommonIntegrationTests.S3;
using HootOut.Contracts.ChatServers.Services;
using HootOut.Contracts.Common;
using HootOut.Contracts.Common.Exceptions;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Contracts.Users.Dtos;

namespace HootOut.ChatServers.IntegrationTests.Services
{
    /// <summary>
    /// Kicking a member out of a server: who can do it, who can be kicked and what is left after the kick.
    /// </summary>
    [Collection("IntegrationTests")]
    public class ChatServerServiceKickTests : IClassFixture<PostgresTestContainer>, IClassFixture<TestS3Container>, IAsyncLifetime
    {
        private readonly IContainer container;
        private readonly ClearAllTables clearTables;
        private readonly IChatServerService chatServerService;
        private readonly IServerMemberRepository memberRepository;
        private readonly ServerPermissionsTestHelper permissions;

        public ChatServerServiceKickTests(PostgresTestContainer postgresContainer)
        {
            var builder = postgresContainer.RegisterTestPersistenceProvider();
            container = builder.Build();

            var testPersistenceProvider = container.Resolve<IPersistenceProvider>();
            Assert.Same(postgresContainer.postgreSQLProvider, testPersistenceProvider);

            clearTables = container.Resolve<ClearAllTables>();
            var defaultValues = container.Resolve<IEnumerable<IDefaultValues>>().OrderBy(x => x.Priority);

            foreach (var value in defaultValues)
            {
                value.InitAsync().Wait();
            }

            chatServerService = container.Resolve<IChatServerService>();
            memberRepository = container.Resolve<IServerMemberRepository>();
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

        #region Kick and what is left after it

        [Fact]
        public async Task Owner_KicksMember_MemberIsNoLongerInTheServer()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member, memberId) = await CreateServerWithMemberAsync(ct);

            await chatServerService.KickServerMemberAsync(server, memberId, owner.Id, ct);

            (await memberRepository.GetServerMemberByUserIdAsync(server, member.Id, ct)).Should().BeNull();
            (await memberRepository.GetServerMemberByIdAsync(server, memberId, ct)).Should().BeNull();

            var members = await chatServerService.GetServerMemberDtosAsync(server, owner.Id, new PageRequest(), ct);
            members.Items.Select(x => x.UserId).Should().Equal(owner.Id);
            members.Total.Should().Be(1);
        }

        [Fact]
        public async Task KickedMember_LosesAccessToTheServer()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member, memberId) = await CreateServerWithMemberAsync(ct);

            await chatServerService.KickServerMemberAsync(server, memberId, owner.Id, ct);

            (await chatServerService.GetServerDtosByUserIdAsync(new PageRequest(), member.Id, ct)).Items.Should().BeEmpty();
            (await chatServerService.GetServerIdsByUserIdAsync(member.Id, ct)).Should().BeEmpty();
            await FluentActions.Awaiting(() => chatServerService.GetServerDtoByIdAsync(server, member.Id, ct))
                .Should().ThrowAsync<ValidationException>();
            await FluentActions.Awaiting(() => chatServerService.ValidateUserIsServerMemberAsync(server, member.Id, ct))
                .Should().ThrowAsync<ValidationException>();
            await FluentActions.Awaiting(() => chatServerService.GetServerMemberDtosAsync(server, member.Id, new PageRequest(), ct))
                .Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task KickedMember_LosesEveryRoleAndPermission()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member, memberId) = await CreateServerWithMemberAsync(ct);
            var custom = await permissions.GrantPermissionsAsync(server, owner.Id, member.Id, ct, ServerPermissionType.CreateChannels);
            var defaultRole = await permissions.GetRoleByTypeAsync(server, owner.Id, ServerRoleType.Default, ct);

            await chatServerService.KickServerMemberAsync(server, memberId, owner.Id, ct);

            (await permissions.GetUserPermissionsAsync(server, member.Id, ct)).Should().BeEmpty();
            (await permissions.PermissionsService.GetMembersInRoleAsync(new PageRequest(), server, custom.Id, owner.Id, ct))
                .Items.Select(x => x.ServerMemberId).Should().NotContain(memberId);
            (await permissions.PermissionsService.GetMembersInRoleAsync(new PageRequest(), server, defaultRole.Id, owner.Id, ct))
                .Items.Select(x => x.ServerMemberId).Should().NotContain(memberId);
        }

        [Fact]
        public async Task KickedMember_CanBeInvitedAgain_AndOnlyGetsTheDefaultRole()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member, memberId) = await CreateServerWithMemberAsync(ct);
            await permissions.GrantPermissionsAsync(server, owner.Id, member.Id, ct, ServerPermissionType.CreateChannels);

            await chatServerService.KickServerMemberAsync(server, memberId, owner.Id, ct);
            var newMemberId = await permissions.JoinServerAsync(server, owner.Id, member, ct);

            newMemberId.Should().NotBe(memberId);
            (await memberRepository.GetServerMemberByUserIdAsync(server, member.Id, ct))!.Id.Should().Be(newMemberId);
            (await permissions.GetUserPermissionsAsync(server, member.Id, ct)).Should().BeEquivalentTo(new[] { ServerPermissionType.SendMessages });
        }

        [Fact]
        public async Task Kick_DoesNotTouchOtherMembersNorOtherServers()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member, memberId) = await CreateServerWithMemberAsync(ct);
            var other = await permissions.CreateUserAsync(ct: ct);
            await permissions.JoinServerAsync(server, owner.Id, other, ct);
            var otherOwner = await permissions.CreateUserAsync(ct: ct);
            var otherServer = await permissions.CreateServerAsync(otherOwner.Id, "other server", ct);
            await permissions.JoinServerAsync(otherServer.Id, otherOwner.Id, member, ct);

            await chatServerService.KickServerMemberAsync(server, memberId, owner.Id, ct);

            (await memberRepository.GetServerMemberByUserIdAsync(server, other.Id, ct)).Should().NotBeNull();
            (await memberRepository.GetServerMemberByUserIdAsync(otherServer.Id, member.Id, ct)).Should().NotBeNull();
            (await permissions.GetUserPermissionsAsync(otherServer.Id, member.Id, ct)).Should().BeEquivalentTo(new[] { ServerPermissionType.SendMessages });
            (await permissions.GetUserPermissionsAsync(server, owner.Id, ct)).Should().Contain(ServerPermissionsTestHelper.AllPermissions);
        }

        #endregion

        #region Who can kick

        [Fact]
        public async Task DefaultMember_CannotKick_ThrowsForbidden()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member, _) = await CreateServerWithMemberAsync(ct);
            var (target, targetMemberId) = await JoinAsync(server, owner, ct);

            var act = () => chatServerService.KickServerMemberAsync(server, targetMemberId, member.Id, ct);

            (await act.Should().ThrowAsync<ForbiddenException>()).Which.RequiredPermission.Should().Be(ServerPermissionType.KickMembers);
            (await memberRepository.GetServerMemberByUserIdAsync(server, target.Id, ct)).Should().NotBeNull();
        }

        [Fact]
        public async Task MemberWithKickMembers_KicksDefaultMember()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, moderator, _) = await CreateServerWithMemberAsync(ct);
            await permissions.GrantPermissionsAsync(server, owner.Id, moderator.Id, ct, ServerPermissionType.KickMembers);
            var (target, targetMemberId) = await JoinAsync(server, owner, ct);

            await chatServerService.KickServerMemberAsync(server, targetMemberId, moderator.Id, ct);

            (await memberRepository.GetServerMemberByUserIdAsync(server, target.Id, ct)).Should().BeNull();
        }

        [Fact]
        public async Task MemberWithKickMembers_KicksMemberWithTheSamePermissions()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, moderator, _) = await CreateServerWithMemberAsync(ct);
            var role = await permissions.GrantPermissionsAsync(server, owner.Id, moderator.Id, ct, ServerPermissionType.KickMembers);
            var (target, targetMemberId) = await JoinAsync(server, owner, ct);
            await permissions.AssignRoleAsync(server, owner.Id, role.Id, target.Id, ct);

            await chatServerService.KickServerMemberAsync(server, targetMemberId, moderator.Id, ct);

            (await memberRepository.GetServerMemberByUserIdAsync(server, target.Id, ct)).Should().BeNull();
        }

        [Fact]
        public async Task MemberWithKickMembers_CannotKickMemberWithMorePermissions()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, moderator, _) = await CreateServerWithMemberAsync(ct);
            await permissions.GrantPermissionsAsync(server, owner.Id, moderator.Id, ct, ServerPermissionType.KickMembers);
            var (target, targetMemberId) = await JoinAsync(server, owner, ct);
            await permissions.GrantPermissionsAsync(server, owner.Id, target.Id, ct, ServerPermissionType.KickMembers, ServerPermissionType.CreateChannels);

            await FluentActions.Awaiting(() => chatServerService.KickServerMemberAsync(server, targetMemberId, moderator.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();
            (await memberRepository.GetServerMemberByUserIdAsync(server, target.Id, ct)).Should().NotBeNull();
        }

        [Fact]
        public async Task MemberWithKickMembers_CannotKickAnAdmin()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, moderator, _) = await CreateServerWithMemberAsync(ct);
            // Every permission, but not the Admin role
            await permissions.GrantPermissionsAsync(server, owner.Id, moderator.Id, ct, ServerPermissionsTestHelper.AllPermissions);
            var (admin, adminMemberId) = await JoinAsync(server, owner, ct);
            await AssignAdminAsync(server, owner, admin, ct);

            await FluentActions.Awaiting(() => chatServerService.KickServerMemberAsync(server, adminMemberId, moderator.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();
            (await memberRepository.GetServerMemberByUserIdAsync(server, admin.Id, ct)).Should().NotBeNull();
        }

        [Fact]
        public async Task Admin_KicksAnotherAdmin()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, admin, _) = await CreateServerWithMemberAsync(ct);
            await AssignAdminAsync(server, owner, admin, ct);
            var (otherAdmin, otherAdminMemberId) = await JoinAsync(server, owner, ct);
            await AssignAdminAsync(server, owner, otherAdmin, ct);

            await chatServerService.KickServerMemberAsync(server, otherAdminMemberId, admin.Id, ct);

            (await memberRepository.GetServerMemberByUserIdAsync(server, otherAdmin.Id, ct)).Should().BeNull();
            (await permissions.GetUserPermissionsAsync(server, otherAdmin.Id, ct)).Should().BeEmpty();
        }

        [Fact]
        public async Task KickMembersInOtherServer_DoesNotApply()
        {
            var ct = TestContext.Current.CancellationToken;
            var (serverA, ownerA, moderator, _) = await CreateServerWithMemberAsync(ct);
            await permissions.GrantPermissionsAsync(serverA, ownerA.Id, moderator.Id, ct, ServerPermissionType.KickMembers);
            var ownerB = await permissions.CreateUserAsync(ct: ct);
            var serverB = await permissions.CreateServerAsync(ownerB.Id, "server B", ct);
            await permissions.JoinServerAsync(serverB.Id, ownerB.Id, moderator, ct);
            var (target, targetMemberId) = await JoinAsync(serverB.Id, ownerB, ct);

            await FluentActions.Awaiting(() => chatServerService.KickServerMemberAsync(serverB.Id, targetMemberId, moderator.Id, ct))
                .Should().ThrowAsync<ForbiddenException>();
            (await memberRepository.GetServerMemberByUserIdAsync(serverB.Id, target.Id, ct)).Should().NotBeNull();
        }

        [Fact]
        public async Task NotAMember_CannotKick_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, _, member, memberId) = await CreateServerWithMemberAsync(ct);
            var outsider = await permissions.CreateUserAsync(ct: ct);
            // The owner of another server is not Admin here
            await permissions.CreateServerAsync(outsider.Id, "outsider server", ct);

            await FluentActions.Awaiting(() => chatServerService.KickServerMemberAsync(server, memberId, outsider.Id, ct))
                .Should().ThrowAsync<ValidationException>();
            (await memberRepository.GetServerMemberByUserIdAsync(server, member.Id, ct)).Should().NotBeNull();
        }

        [Fact]
        public async Task KickedModerator_CannotKickAnymore()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, moderator, moderatorMemberId) = await CreateServerWithMemberAsync(ct);
            await permissions.GrantPermissionsAsync(server, owner.Id, moderator.Id, ct, ServerPermissionType.KickMembers);
            var (target, targetMemberId) = await JoinAsync(server, owner, ct);

            await chatServerService.KickServerMemberAsync(server, moderatorMemberId, owner.Id, ct);

            await FluentActions.Awaiting(() => chatServerService.KickServerMemberAsync(server, targetMemberId, moderator.Id, ct))
                .Should().ThrowAsync<ValidationException>();
            (await memberRepository.GetServerMemberByUserIdAsync(server, target.Id, ct)).Should().NotBeNull();
        }

        #endregion

        #region Who can be kicked

        [Fact]
        public async Task NobodyCanKickTheOwner()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, admin, _) = await CreateServerWithMemberAsync(ct);
            await AssignAdminAsync(server, owner, admin, ct);
            var ownerMemberId = await permissions.GetServerMemberIdAsync(server, owner.Id, ct);

            await FluentActions.Awaiting(() => chatServerService.KickServerMemberAsync(server, ownerMemberId, admin.Id, ct))
                .Should().ThrowAsync<ValidationException>();
            (await memberRepository.GetServerMemberByUserIdAsync(server, owner.Id, ct)).Should().NotBeNull();
        }

        [Fact]
        public async Task Owner_CannotKickItself()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, _, _) = await CreateServerWithMemberAsync(ct);
            var ownerMemberId = await permissions.GetServerMemberIdAsync(server, owner.Id, ct);

            await FluentActions.Awaiting(() => chatServerService.KickServerMemberAsync(server, ownerMemberId, owner.Id, ct))
                .Should().ThrowAsync<ValidationException>();
            (await memberRepository.GetServerMemberByUserIdAsync(server, owner.Id, ct)).Should().NotBeNull();
        }

        [Fact]
        public async Task Moderator_CannotKickItself()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, moderator, moderatorMemberId) = await CreateServerWithMemberAsync(ct);
            await permissions.GrantPermissionsAsync(server, owner.Id, moderator.Id, ct, ServerPermissionType.KickMembers);

            await FluentActions.Awaiting(() => chatServerService.KickServerMemberAsync(server, moderatorMemberId, moderator.Id, ct))
                .Should().ThrowAsync<ValidationException>();
            (await memberRepository.GetServerMemberByUserIdAsync(server, moderator.Id, ct)).Should().NotBeNull();
        }

        [Fact]
        public async Task MemberOfAnotherServer_ThrowsValidation_AndIsNotKicked()
        {
            var ct = TestContext.Current.CancellationToken;
            var (serverA, ownerA, _, _) = await CreateServerWithMemberAsync(ct);
            var ownerB = await permissions.CreateUserAsync(ct: ct);
            var serverB = await permissions.CreateServerAsync(ownerB.Id, "server B", ct);
            var (memberB, memberBId) = await JoinAsync(serverB.Id, ownerB, ct);

            // The owner of A uses the member id of server B with the id of server A
            await FluentActions.Awaiting(() => chatServerService.KickServerMemberAsync(serverA, memberBId, ownerA.Id, ct))
                .Should().ThrowAsync<ValidationException>();
            (await memberRepository.GetServerMemberByUserIdAsync(serverB.Id, memberB.Id, ct)).Should().NotBeNull();
        }

        [Fact]
        public async Task UnknownMember_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, _, _) = await CreateServerWithMemberAsync(ct);

            await FluentActions.Awaiting(() => chatServerService.KickServerMemberAsync(server, Guid.NewGuid(), owner.Id, ct))
                .Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task KickTwice_SecondTimeThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, _, memberId) = await CreateServerWithMemberAsync(ct);

            await chatServerService.KickServerMemberAsync(server, memberId, owner.Id, ct);

            await FluentActions.Awaiting(() => chatServerService.KickServerMemberAsync(server, memberId, owner.Id, ct))
                .Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public async Task UserId_InsteadOfMemberId_ThrowsValidation()
        {
            var ct = TestContext.Current.CancellationToken;
            var (server, owner, member, _) = await CreateServerWithMemberAsync(ct);

            await FluentActions.Awaiting(() => chatServerService.KickServerMemberAsync(server, member.Id, owner.Id, ct))
                .Should().ThrowAsync<ValidationException>();
            (await memberRepository.GetServerMemberByUserIdAsync(server, member.Id, ct)).Should().NotBeNull();
        }

        #endregion

        #region Helpers

        /// <summary>A server with its owner and one member that joined through an invitation (Member role only).</summary>
        private async Task<(Guid server, UserDto owner, UserDto member, Guid memberId)> CreateServerWithMemberAsync(CancellationToken ct)
        {
            var owner = await permissions.CreateUserAsync(ct: ct);
            var server = await permissions.CreateServerAsync(owner.Id, ct: ct);
            var (member, memberId) = await JoinAsync(server.Id, owner, ct);
            return (server.Id, owner, member, memberId);
        }

        private async Task<(UserDto user, Guid memberId)> JoinAsync(Guid serverId, UserDto inviter, CancellationToken ct)
        {
            var user = await permissions.CreateUserAsync(ct: ct);
            var memberId = await permissions.JoinServerAsync(serverId, inviter.Id, user, ct);
            return (user, memberId);
        }

        private async Task AssignAdminAsync(Guid serverId, UserDto owner, UserDto user, CancellationToken ct)
        {
            var adminRole = await permissions.GetRoleByTypeAsync(serverId, owner.Id, ServerRoleType.Admin, ct);
            await permissions.AssignRoleAsync(serverId, owner.Id, adminRole.Id, user.Id, ct);
        }

        #endregion
    }
}
