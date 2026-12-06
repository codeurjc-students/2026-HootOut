using FluentAssertions;
using HootOut.ChatServers.Entities;
using HootOut.CommonDomain.Persistence;
using HootOut.Contracts.Common.Saver;
using HootOut.Permissions.Entities;
using HootOut.PostgreSQL.Savers.ChatServers;
using Moq;

namespace HootOut.PostgreSQL.UnitTests.Savers.ChatServers
{
    public class ChatServerSaverTests
    {
        [Fact]
        public void Constructor_NullProvider_ThrowsArgumentNullException()
        {
            var act = () => new ChatServerSaver(null!, null!, null!, null!);

            act.Should().Throw<ArgumentNullException>()
                .WithParameterName("provider");
        }

        [Fact]
        public void Constructor_ValidProvider_DoesNotThrow()
        {
            var provider = new Mock<IPersistenceProvider>();
            var roleSaver = new Mock<ISaver<ServerRole>>();
            var memberRoleSaver = new Mock<ISaver<MemberRole>>();
            var permissionSaver = new Mock<ISaver<RolePermission>>();

            var act = () => new ChatServerSaver(provider.Object, roleSaver.Object, memberRoleSaver.Object, permissionSaver.Object);

            act.Should().NotThrow();
        }

        [Fact]
        public async Task SaveAsync_ConnectionFails_PropagatesProviderExceptionAndPassesToken()
        {
            using var cts = new CancellationTokenSource();
            var provider = new Mock<IPersistenceProvider>(MockBehavior.Strict);
            provider
                .Setup(p => p.OpenConnectionAsync(cts.Token))
                .ThrowsAsync(new InvalidOperationException("connection failed"));

            var roleSaver = new Mock<ISaver<ServerRole>>();
            var memberRoleSaver = new Mock<ISaver<MemberRole>>();
            var permissionSaver = new Mock<ISaver<RolePermission>>();

            var saver = new ChatServerSaver(provider.Object, roleSaver.Object, memberRoleSaver.Object, permissionSaver.Object);

            var act = () => saver.SaveAsync(Persistable.CreateNew<ChatServer>(), cts.Token);

            // Opening the connection happens outside the try/catch, so the exception is not wrapped
            await act.Should().ThrowExactlyAsync<InvalidOperationException>()
                .WithMessage("connection failed");
            provider.Verify(p => p.OpenConnectionAsync(cts.Token), Times.Once);
        }
    }
}
