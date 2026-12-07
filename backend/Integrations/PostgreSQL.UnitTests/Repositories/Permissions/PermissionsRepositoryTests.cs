using FluentAssertions;
using HootOut.CommonDomain.Persistence;
using HootOut.Contracts.Common;
using HootOut.Contracts.Permissions.Enums;
using HootOut.PostgreSQL.Repositories.Permissions;
using Moq;

namespace HootOut.PostgreSQL.UnitTests.Repositories.Permissions
{
    public class PermissionsRepositoryTests
    {
        public static TheoryData<string> RepositoryMethods =>
        [
            nameof(PermissionsRepository.GetServerRoleByServerIdAndName),
            nameof(PermissionsRepository.GetServerRoleByIdAsync),
            nameof(PermissionsRepository.GetServerDefaultRoleAsync),
            nameof(PermissionsRepository.GetServerRolesAsync),
            nameof(PermissionsRepository.GetRolePermissionsByIdAsync),
            nameof(PermissionsRepository.GetUserPermissionsInServerAsync),
            nameof(PermissionsRepository.UpdateRolePermissionsAsync),
            nameof(PermissionsRepository.IsUserAServerAdmin),
            nameof(PermissionsRepository.IsActiveServerMemberAsync),
            nameof(PermissionsRepository.IsServerOwnerMemberAsync),
            nameof(PermissionsRepository.GetMemberRoleByMemberId),
            nameof(PermissionsRepository.GetMembersInRoleAsync),
            nameof(PermissionsRepository.GetMembersNotInRoleAsync),
        ];

        [Fact]
        public void Constructor_NullProvider_ThrowsArgumentNullException()
        {
            var act = () => new PermissionsRepository(null!);

            act.Should().Throw<ArgumentNullException>()
                .WithParameterName("provider");
        }

        [Fact]
        public void Constructor_ValidProvider_DoesNotThrow()
        {
            var provider = new Mock<IPersistenceProvider>();

            var act = () => new PermissionsRepository(provider.Object);

            act.Should().NotThrow();
        }

        [Theory]
        [MemberData(nameof(RepositoryMethods))]
        public async Task AnyMethod_ConnectionFails_PropagatesProviderExceptionAndPassesToken(string method)
        {
            using var cts = new CancellationTokenSource();
            var provider = new Mock<IPersistenceProvider>(MockBehavior.Strict);
            provider
                .Setup(p => p.OpenConnectionAsync(cts.Token))
                .ThrowsAsync(new InvalidOperationException("connection failed"));

            var repository = new PermissionsRepository(provider.Object);

            var act = () => Invoke(repository, method, cts.Token);

            await act.Should().ThrowExactlyAsync<InvalidOperationException>()
                .WithMessage("connection failed");
            provider.Verify(p => p.OpenConnectionAsync(cts.Token), Times.Once);
        }

        private static Task Invoke(PermissionsRepository repository, string method, CancellationToken ct) => method switch
        {
            nameof(PermissionsRepository.GetServerRoleByServerIdAndName) => repository.GetServerRoleByServerIdAndName(Guid.NewGuid(), "role", ct),
            nameof(PermissionsRepository.GetServerRoleByIdAsync) => repository.GetServerRoleByIdAsync(Guid.NewGuid(), Guid.NewGuid(), ct),
            nameof(PermissionsRepository.GetServerDefaultRoleAsync) => repository.GetServerDefaultRoleAsync(Guid.NewGuid(), ct),
            nameof(PermissionsRepository.GetServerRolesAsync) => repository.GetServerRolesAsync(new PageRequest(), Guid.NewGuid(), ct),
            nameof(PermissionsRepository.GetRolePermissionsByIdAsync) => repository.GetRolePermissionsByIdAsync(Guid.NewGuid(), ct),
            nameof(PermissionsRepository.GetUserPermissionsInServerAsync) => repository.GetUserPermissionsInServerAsync(Guid.NewGuid(), Guid.NewGuid(), ct),
            nameof(PermissionsRepository.UpdateRolePermissionsAsync) => repository.UpdateRolePermissionsAsync(Guid.NewGuid(), [ServerPermissionType.SendMessages], [], ct),
            nameof(PermissionsRepository.IsUserAServerAdmin) => repository.IsUserAServerAdmin(Guid.NewGuid(), Guid.NewGuid(), ct),
            nameof(PermissionsRepository.IsActiveServerMemberAsync) => repository.IsActiveServerMemberAsync(Guid.NewGuid(), Guid.NewGuid(), ct),
            nameof(PermissionsRepository.IsServerOwnerMemberAsync) => repository.IsServerOwnerMemberAsync(Guid.NewGuid(), Guid.NewGuid(), ct),
            nameof(PermissionsRepository.GetMemberRoleByMemberId) => repository.GetMemberRoleByMemberId(Guid.NewGuid(), Guid.NewGuid(), ct),
            nameof(PermissionsRepository.GetMembersInRoleAsync) => repository.GetMembersInRoleAsync(new PageRequest(), Guid.NewGuid(), Guid.NewGuid(), ct),
            nameof(PermissionsRepository.GetMembersNotInRoleAsync) => repository.GetMembersNotInRoleAsync(new PageRequest(), Guid.NewGuid(), Guid.NewGuid(), ct),
            _ => throw new ArgumentOutOfRangeException(nameof(method), method, null)
        };
    }
}
