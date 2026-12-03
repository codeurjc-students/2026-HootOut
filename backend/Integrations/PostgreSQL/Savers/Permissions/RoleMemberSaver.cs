using Dapper;
using HootOut.CommonDomain.Persistence;
using HootOut.Contracts.Common.Saver;
using HootOut.Permissions.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace HootOut.PostgreSQL.Savers.Permissions
{
    public class RoleMemberSaver : ISaver<MemberRole>
    {
        private readonly IPersistenceProvider provider;
        public RoleMemberSaver (IPersistenceProvider provider)
        {
            this.provider = provider ?? throw new ArgumentNullException (nameof (provider));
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
