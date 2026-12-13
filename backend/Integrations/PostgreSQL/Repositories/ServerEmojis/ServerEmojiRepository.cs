using Dapper;
using HootOut.CommonDomain.Persistence;
using HootOut.Contracts.MediaFile.Dtos;
using HootOut.Contracts.ServerEmojis.Dtos;
using HootOut.ServerEmojis.Entities;
using HootOut.ServerEmojis.Repositories;

namespace HootOut.PostgreSQL.Repositories.ServerEmojis
{
    public sealed class ServerEmojiRepository : IServerEmojiRepository
    {
        private readonly IPersistenceProvider provider;

        public ServerEmojiRepository(IPersistenceProvider provider)
        {
            this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
        }

        private const string emojiColumns =
        """ e."Id", e."Name", e."ChatServerId", e."MediaFileId", e."CreatorId", e."CreatedAt", e."ModifiedAt" """;

        private const string emojiDtoQuery =
        $"""
        SELECT {emojiColumns}, f."FileName", f."ContentType"
        FROM "HootOut"."ServerEmoji" e
        INNER JOIN "HootOut"."MediaFile" f ON f."Id" = e."MediaFileId"
        WHERE e."ChatServerId" = @ServerId AND e."Deleted" = FALSE
        """;

        public async Task<IEnumerable<ServerEmojiDto>> GetServerEmojisAsync(Guid serverId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.QueryAsync<ServerEmojiDto>(new CommandDefinition(
                $"""
                {emojiDtoQuery}
                ORDER BY e."CreatedAt", e."Id";
                """, new { ServerId = serverId }, cancellationToken: ct));
        }

        public async Task<ServerEmojiDto?> GetServerEmojiDtoByIdAsync(Guid serverId, Guid emojiId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.QuerySingleOrDefaultAsync<ServerEmojiDto?>(new CommandDefinition(
                $"""
                {emojiDtoQuery}
                AND e."Id" = @EmojiId;
                """, new { ServerId = serverId, EmojiId = emojiId }, cancellationToken: ct));
        }

        public async Task<ServerEmoji?> GetServerEmojiByIdAsync(Guid serverId, Guid emojiId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.QuerySingleOrDefaultAsync<ServerEmoji?>(new CommandDefinition(
                $"""
                SELECT {emojiColumns}, e."Deleted"
                FROM "HootOut"."ServerEmoji" e
                WHERE e."Id" = @EmojiId AND e."ChatServerId" = @ServerId AND e."Deleted" = FALSE;
                """, new { ServerId = serverId, EmojiId = emojiId }, cancellationToken: ct));
        }

        public async Task<bool> ExistsServerEmojiWithNameAsync(Guid serverId, string name, Guid? excludeEmojiId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.ExecuteScalarAsync<bool>(new CommandDefinition(
                """
                SELECT EXISTS (
                    SELECT 1
                    FROM "HootOut"."ServerEmoji" e
                    WHERE e."ChatServerId" = @ServerId
                      AND lower(e."Name") = lower(@Name)
                      AND e."Deleted" = FALSE
                      AND (@ExcludeId::uuid IS NULL OR e."Id" <> @ExcludeId::uuid)
                );
                """, new { ServerId = serverId, Name = name, ExcludeId = excludeEmojiId }, cancellationToken: ct));
        }

        public async Task<int> CountServerEmojisAsync(Guid serverId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                """
                SELECT COUNT(*)
                FROM "HootOut"."ServerEmoji" e
                WHERE e."ChatServerId" = @ServerId AND e."Deleted" = FALSE;
                """, new { ServerId = serverId }, cancellationToken: ct));
        }

        public async Task<MediaFileDto?> GetMediaFileAsync(Guid mediaFileId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.QuerySingleOrDefaultAsync<MediaFileDto?>(new CommandDefinition(
                """
                SELECT f."Id", f."OwnerId", f."FileName", f."ContentType", f."BytesSize"
                FROM "HootOut"."MediaFile" f
                WHERE f."Id" = @Id AND f."Deleted" = FALSE;
                """, new { Id = mediaFileId }, cancellationToken: ct));
        }

        public async Task<IEnumerable<ServerEmojiDto>> GetConversationEmojisAsync(Guid conversationId, IReadOnlyCollection<Guid> emojiIds, CancellationToken ct)
        {
            if (emojiIds.Count == 0)
            {
                return [];
            }

            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.QueryAsync<ServerEmojiDto>(new CommandDefinition(
                $"""
                SELECT {emojiColumns}, f."FileName", f."ContentType"
                FROM "HootOut"."ServerEmoji" e
                INNER JOIN "HootOut"."MediaFile" f ON f."Id" = e."MediaFileId"
                INNER JOIN "HootOut"."ChatChannel" c ON c."ChatServerId" = e."ChatServerId"
                WHERE c."ChatConversationId" = @ConversationId
                  AND e."Id" = ANY(@Ids)
                  AND e."Deleted" = FALSE;
                """, new { ConversationId = conversationId, Ids = emojiIds.ToArray() }, cancellationToken: ct));
        }
    }
}
