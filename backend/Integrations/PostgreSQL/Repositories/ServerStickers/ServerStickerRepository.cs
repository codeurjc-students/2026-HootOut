using Dapper;
using HootOut.CommonDomain.Persistence;
using HootOut.Contracts.MediaFile.Dtos;
using HootOut.Contracts.ServerStickers.Dtos;
using HootOut.ServerStickers.Entities;
using HootOut.ServerStickers.Repositories;

namespace HootOut.PostgreSQL.Repositories.ServerStickers
{
    public sealed class ServerStickerRepository : IServerStickerRepository
    {
        private readonly IPersistenceProvider provider;

        public ServerStickerRepository(IPersistenceProvider provider)
        {
            this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
        }

        private const string stickerColumns =
        """ e."Id", e."Name", e."ChatServerId", e."MediaFileId", e."CreatorId", e."CreatedAt", e."ModifiedAt" """;

        private const string stickerDtoQuery =
        $"""
        SELECT {stickerColumns}, f."FileName", f."ContentType"
        FROM "HootOut"."ServerSticker" e
        INNER JOIN "HootOut"."MediaFile" f ON f."Id" = e."MediaFileId"
        WHERE e."ChatServerId" = @ServerId AND e."Deleted" = FALSE
        """;

        public async Task<IEnumerable<ServerStickerDto>> GetServerStickersAsync(Guid serverId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.QueryAsync<ServerStickerDto>(new CommandDefinition(
                $"""
                {stickerDtoQuery}
                ORDER BY e."CreatedAt", e."Id";
                """, new { ServerId = serverId }, cancellationToken: ct));
        }

        public async Task<ServerStickerDto?> GetServerStickerDtoByIdAsync(Guid serverId, Guid stickerId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.QuerySingleOrDefaultAsync<ServerStickerDto?>(new CommandDefinition(
                $"""
                {stickerDtoQuery}
                AND e."Id" = @StickerId;
                """, new { ServerId = serverId, StickerId = stickerId }, cancellationToken: ct));
        }

        public async Task<ServerSticker?> GetServerStickerByIdAsync(Guid serverId, Guid stickerId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.QuerySingleOrDefaultAsync<ServerSticker?>(new CommandDefinition(
                $"""
                SELECT {stickerColumns}, e."Deleted"
                FROM "HootOut"."ServerSticker" e
                WHERE e."Id" = @StickerId AND e."ChatServerId" = @ServerId AND e."Deleted" = FALSE;
                """, new { ServerId = serverId, StickerId = stickerId }, cancellationToken: ct));
        }

        public async Task<int> CountServerStickersAsync(Guid serverId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                """
                SELECT COUNT(*)
                FROM "HootOut"."ServerSticker" e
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

        public async Task<IEnumerable<ServerStickerDto>> GetConversationStickersAsync(Guid conversationId, IReadOnlyCollection<Guid> stickerIds, CancellationToken ct)
        {
            if (stickerIds.Count == 0)
            {
                return [];
            }

            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.QueryAsync<ServerStickerDto>(new CommandDefinition(
                $"""
                SELECT {stickerColumns}, f."FileName", f."ContentType"
                FROM "HootOut"."ServerSticker" e
                INNER JOIN "HootOut"."MediaFile" f ON f."Id" = e."MediaFileId"
                INNER JOIN "HootOut"."ChatChannel" c ON c."ChatServerId" = e."ChatServerId"
                WHERE c."ChatConversationId" = @ConversationId
                  AND e."Id" = ANY(@Ids)
                  AND e."Deleted" = FALSE;
                """, new { ConversationId = conversationId, Ids = stickerIds.ToArray() }, cancellationToken: ct));
        }

        public async Task<IEnumerable<(Guid MessageId, ServerStickerDto Sticker)>> GetMessagesStickersAsync(Guid conversationId, IReadOnlyCollection<Guid> messageIds, CancellationToken ct)
        {
            if (messageIds.Count == 0)
            {
                return [];
            }

            await using var conn = await provider.OpenConnectionAsync(ct);

            var rows = await conn.QueryAsync<Guid, ServerStickerDto, (Guid, ServerStickerDto)>(new CommandDefinition(
                $"""
                SELECT ms."MessageId", {stickerColumns}, f."FileName", f."ContentType"
                FROM "HootOut"."ChatMessageSticker" ms
                INNER JOIN "HootOut"."ChatMessage" m ON m."Id" = ms."MessageId"
                INNER JOIN "HootOut"."ServerSticker" e ON e."Id" = ms."StickerId"
                INNER JOIN "HootOut"."MediaFile" f ON f."Id" = e."MediaFileId"
                WHERE m."ChatConversationId" = @ConversationId
                  AND ms."MessageId" = ANY(@Ids)
                  AND e."Deleted" = FALSE;
                """, new { ConversationId = conversationId, Ids = messageIds.ToArray() }, cancellationToken: ct),
                (messageId, sticker) => (messageId, sticker),
                splitOn: "Id");
            return rows;
        }
    }
}
