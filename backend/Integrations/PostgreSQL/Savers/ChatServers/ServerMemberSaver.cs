using Dapper;
using HootOut.ChatServers.Entities;
using HootOut.CommonDomain.Persistence;
using HootOut.Contracts.Common.Saver;
using System.Data.Common;

namespace HootOut.PostgreSQL.Savers.ChatServers
{
    public class ServerMemberSaver : ISaver<ServerMember>
    {
        private readonly IPersistenceProvider provider;

        public ServerMemberSaver(IPersistenceProvider provider)
        {
            this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
        }

        public async Task SaveAsync(ServerMember item, CancellationToken ct = default)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);

            try
            {
                await SaveAsync(item, tx, ct);
                await tx.CommitAsync(ct);
            }
            catch (Exception ex)
            {
                var msg = $"Error while trying to save server member {item.Id}";
                throw new Exception(msg, ex);
            }
        }

        public async Task DeleteAsync(ServerMember item, CancellationToken ct = default)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);

            try
            {
                await DeleteAsync(item, tx, ct);
                await tx.CommitAsync(ct);
            }
            catch (Exception ex)
            {
                var msg = $"Error while trying to delete server member {item.Id}";
                throw new Exception(msg, ex);
            }
        }

        /// <summary>Soft delete: the member leaves the server but its row stays (and the user can be invited again).</summary>
        public async Task DeleteAsync(ServerMember item, DbTransaction tx, CancellationToken ct = default)
        {
            item.Deleted = true;
            item.ModifiedAt = DateTime.UtcNow;

            await tx.Connection!.ExecuteAsync(
                   new CommandDefinition("""
                UPDATE "HootOut"."ServerMember"
                SET
                    "Deleted" = TRUE,
                    "ModifiedAt" = @ModifiedAt
                WHERE "Id" = @Id
               """, new { item.Id, item.ModifiedAt }, tx, cancellationToken: ct));
        }

        public async Task SaveAsync(ServerMember item, DbTransaction tx, CancellationToken ct = default)
        {
            await tx.Connection!.ExecuteAsync(
                   new CommandDefinition("""
                INSERT INTO "HootOut"."ServerMember" ("Id", "ChatServerId", "UserId", "InvitationId", "CreatedAt", "ModifiedAt") 
                   VALUES (@Id, @ChatServerId, @UserId, @InvitationId, @CreatedAt, @ModifiedAt) 
               """, item, tx, cancellationToken: ct));
        }
    }
}
