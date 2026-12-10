using Dapper;
using HootOut.CommonDomain.Persistence;
using HootOut.Contracts.Common.Saver;
using HootOut.ServerEmojis.Entities;
using System.Data.Common;

namespace HootOut.PostgreSQL.Savers.ServerEmojis
{
    public sealed class ServerEmojiSaver : ISaver<ServerEmoji>
    {
        private readonly IPersistenceProvider provider;

        public ServerEmojiSaver(IPersistenceProvider provider)
        {
            this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
        }

        public async Task SaveAsync(ServerEmoji item, CancellationToken ct = default)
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
                var msg = $"Error while trying to save Server Emoji {item.Id}";
                throw new Exception(msg, ex);
            }
        }

        public async Task SaveAsync(ServerEmoji item, DbTransaction tx, CancellationToken ct = default)
        {
            await tx.Connection!.ExecuteAsync(
                new CommandDefinition("""
            INSERT INTO "HootOut"."ServerEmoji" ("Id", "Name", "ChatServerId", "MediaFileId", "CreatorId", "Deleted", "CreatedAt", "ModifiedAt")
                VALUES (@Id, @Name, @ChatServerId, @MediaFileId, @CreatorId, @Deleted, @CreatedAt, @ModifiedAt)
            ON CONFLICT ("Id") DO UPDATE
                    SET "Name" = @Name,
                        "ModifiedAt" = @ModifiedAt
            """, item, tx, cancellationToken: ct));
        }

        public async Task DeleteAsync(ServerEmoji item, CancellationToken ct = default)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);

            try
            {
                await conn.ExecuteAsync(new CommandDefinition(
                    """
                    UPDATE "HootOut"."ServerEmoji"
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
                var msg = $"Error while trying to delete Server Emoji {item.Id}";
                throw new Exception(msg, ex);
            }
        }
    }
}
