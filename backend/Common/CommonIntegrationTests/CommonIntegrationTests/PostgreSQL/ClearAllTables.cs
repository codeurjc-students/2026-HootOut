using Dapper;
using HootOut.CommonDomain.Persistence;
using HootOut.CommonIntegrationTests.Services;

namespace HootOut.CommonIntegrationTests.PostgreSQL
{
    public class ClearAllTables
    {
        private IPersistenceProvider persistenceProvider;

        public ClearAllTables(IPersistenceProvider persistenceProvicer)
        {
            this.persistenceProvider = persistenceProvicer ?? throw new ArgumentNullException(nameof(persistenceProvicer));
        }

        public async Task ClearTablesAsync(CancellationToken ct = default)
        {
            if (persistenceProvider is not TestContainerPostgreSQLProvider)
            {
                throw new InvalidOperationException("The persistence provider is not the Testing persistence provider.");
            }

            await using var conn = await persistenceProvider.OpenConnectionAsync(ct);

            await conn.ExecuteAsync("""TRUNCATE TABLE "HootOut"."UserInfo" CASCADE;""");
            await conn.ExecuteAsync("""TRUNCATE TABLE "HootOut"."ChatServer" CASCADE;""");
            await conn.ExecuteAsync("""TRUNCATE TABLE "HootOut"."ChatChannel" CASCADE;""");
            await conn.ExecuteAsync("""TRUNCATE TABLE "HootOut"."ChatMessage" CASCADE;""");
            await conn.ExecuteAsync("""TRUNCATE TABLE "HootOut"."MediaFile" CASCADE;""");
            await conn.ExecuteAsync("""TRUNCATE TABLE "HootOut"."ChatMessageAttachment" CASCADE;""");
            await conn.ExecuteAsync("""TRUNCATE TABLE "HootOut"."FriendRequest" CASCADE;""");
            await conn.ExecuteAsync("""TRUNCATE TABLE "HootOut"."FriendRelation" CASCADE;""");
            await conn.ExecuteAsync("""TRUNCATE TABLE "HootOut"."DirectConversation" CASCADE;""");
            await conn.ExecuteAsync("""TRUNCATE TABLE "HootOut"."ChatConversation" CASCADE;""");
            await conn.ExecuteAsync("""TRUNCATE TABLE "HootOut"."ServerRole" CASCADE;""");
            await conn.ExecuteAsync("""TRUNCATE TABLE "HootOut"."MemberRole" CASCADE;""");
            await conn.ExecuteAsync("""TRUNCATE TABLE "HootOut"."RolePermission" CASCADE;""");
            await conn.ExecuteAsync("""TRUNCATE TABLE "HootOut"."ServerEmoji" CASCADE;""");
            await conn.ExecuteAsync("""TRUNCATE TABLE "HootOut"."ServerSticker" CASCADE;""");
            await conn.ExecuteAsync("""TRUNCATE TABLE "HootOut"."ChatMessageSticker" CASCADE;""");
        }
    }
}
