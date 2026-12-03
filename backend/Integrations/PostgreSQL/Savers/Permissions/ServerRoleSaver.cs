using Dapper;
using HootOut.CommonDomain.Persistence;
using HootOut.Contracts.Common.Saver;
using HootOut.Permissions.Entities;
using System.Data.Common;

namespace HootOut.PostgreSQL.Savers.Permissions
{
    public sealed class ServerRoleSaver : ISaver<ServerRole>
    {
        private readonly IPersistenceProvider provider;

        public ServerRoleSaver(IPersistenceProvider provider)
        {
            this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
        }

        public async Task SaveAsync(ServerRole item, CancellationToken ct = default)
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
                var msg = $"Error while trying to save Server Role {item.Id}";
                throw new Exception(msg, ex);
            }
        }

        public async Task SaveAsync(ServerRole item, DbTransaction tx, CancellationToken ct = default)
        {  
            await tx.Connection!.ExecuteAsync(
                new CommandDefinition("""
            INSERT INTO "HootOut"."ServerRole" ("Id", "Name", "ChatServerId", "Type", "Deleted", "CreatedAt", "ModifiedAt") 
                VALUES (@Id, @Name, @ChatServerId, @Type, @Deleted, @CreatedAt, @ModifiedAt)
            ON CONFLICT ("Id") DO UPDATE
                    SET "Name" = @Name,
                        "ModifiedAt" = @ModifiedAt
            """, item, tx, cancellationToken: ct));  
        }

        public async Task DeleteAsync(ServerRole item, CancellationToken ct = default)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);

            try
            {
                await conn.ExecuteAsync(new CommandDefinition(
                    """ 
                    UPDATE "HootOut"."ServerRole"
                    SET 
                        "Deleted" = True,
                        "ModifiedAt" = @ModifiedAt
                    WHERE "Id" = @Id
                    """, new
                    {
                        item.Id,
                        ModifiedAt = DateTime.UtcNow
                    }, tx, cancellationToken: ct));
                await tx.CommitAsync(ct);
            }
            catch (Exception ex)
            {
                var msg = $"Error while trying to delete Server Role {item.Id}";
                throw new Exception(msg, ex);
            }
        }
    }
}
