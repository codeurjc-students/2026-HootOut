using Dapper;
using HootOut.CommonDomain.Persistence;
using HootOut.Contracts.Common.Saver;
using HootOut.Permissions.Entities;
using System.Data.Common;

namespace HootOut.PostgreSQL.Savers.Permissions
{
    public class RoleMemberSaver : ISaver<MemberRole>
    {
        private readonly IPersistenceProvider provider;
        public RoleMemberSaver(IPersistenceProvider provider)
        {
            this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
        } 
        public async Task SaveAsync(MemberRole item, CancellationToken ct = default)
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
                var msg = $"Error while trying to save Member Role {item.Id}";
                throw new Exception(msg, ex);
            }
        }

        public async Task SaveAsync(MemberRole item, DbTransaction tx, CancellationToken ct = default)
        {
            await tx.Connection!.ExecuteAsync(
                new CommandDefinition("""
            INSERT INTO "HootOut"."MemberRole" ("Id", "ServerRoleId", "ServerMemberId", "CreatedAt", "ModifiedAt") 
                VALUES (@Id, @ServerRoleId, @ServerMemberId, @CreatedAt, @ModifiedAt)
            ON CONFLICT ("Id") DO NOTHING 
            """, item, tx, cancellationToken: ct));
        }

        public async Task DeleteAsync(MemberRole item, CancellationToken ct = default)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);

            try
            {
                await conn.ExecuteAsync(new CommandDefinition(
                    """ 
                    UPDATE "HootOut"."MemberRole"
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
