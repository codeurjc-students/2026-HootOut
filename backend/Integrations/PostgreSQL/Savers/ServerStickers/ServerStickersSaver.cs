using Dapper;
using HootOut.CommonDomain.Persistence;
using HootOut.Contracts.Common.Saver;
using HootOut.ServerStickers.Entities;
using System.Data.Common;

namespace HootOut.PostgreSQL.Savers.ServerStickers
{
    public sealed class ServerStickerSaver : ISaver<ServerSticker>
    {
        private readonly IPersistenceProvider provider;

        public ServerStickerSaver(IPersistenceProvider provider)
        {
            this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
        }

        public async Task SaveAsync(ServerSticker item, CancellationToken ct = default)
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
                var msg = $"Error while trying to save Server Sticker {item.Id}";
                throw new Exception(msg, ex);
            }
        }

        public async Task SaveAsync(ServerSticker item, DbTransaction tx, CancellationToken ct = default)
        {
            await tx.Connection!.ExecuteAsync(
                new CommandDefinition("""
            INSERT INTO "HootOut"."ServerSticker" ("Id", "Name", "ChatServerId", "MediaFileId", "CreatorId", "Deleted", "CreatedAt", "ModifiedAt")
                VALUES (@Id, @Name, @ChatServerId, @MediaFileId, @CreatorId, @Deleted, @CreatedAt, @ModifiedAt)
            ON CONFLICT ("Id") DO UPDATE
                    SET "Name" = @Name,
                        "ModifiedAt" = @ModifiedAt
            """, item, tx, cancellationToken: ct));
        }

        public async Task DeleteAsync(ServerSticker item, CancellationToken ct = default)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);

            try
            {
                await conn.ExecuteAsync(new CommandDefinition(
                    """
                    UPDATE "HootOut"."ServerSticker"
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
                var msg = $"Error while trying to delete Server Sticker {item.Id}";
                throw new Exception(msg, ex);
            }
        }
    }
}
