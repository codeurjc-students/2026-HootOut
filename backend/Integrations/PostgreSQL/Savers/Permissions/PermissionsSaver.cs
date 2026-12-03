using Dapper;
using HootOut.CommonDomain.Persistence;
using HootOut.Contracts.Common.Saver;
using HootOut.Permissions.Entities;
using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Text;

namespace HootOut.PostgreSQL.Savers.Permissions
{
    public  class PermissionsSaver : ISaver<RolePermission>
    {
        private readonly IPersistenceProvider provider;

        public PermissionsSaver(IPersistenceProvider provider)
        {
            this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
        }

        public async Task SaveAsync(RolePermission item, CancellationToken ct = default)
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
                var msg = $"Error while trying to save Role Permission {item.Id}";
                throw new Exception(msg, ex);
            }
        }

        public async Task SaveAsync(RolePermission item, DbTransaction tx, CancellationToken ct = default)
        {
            await tx.Connection!.ExecuteAsync(
                new CommandDefinition("""
            INSERT INTO "HootOut"."RolePermission" ("Id", "ServerRoleId", "Permission", "CreatedAt", "ModifiedAt") 
                VALUES (@Id, @ServerRoleId, @Permission, @CreatedAt, @ModifiedAt)
            ON CONFLICT ("Id") DO NOTHING 
            """, item, tx, cancellationToken: ct));
        }
    }
}
