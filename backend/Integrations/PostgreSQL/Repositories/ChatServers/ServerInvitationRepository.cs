using Dapper;
using HootOut.ChatServers.Entities;
using HootOut.ChatServers.Repositories;
using HootOut.CommonDomain.Persistence;
using HootOut.Contracts.ChatServers.Dtos;
using HootOut.Contracts.Common;
using HootOut.Contracts.Common.Enums;
using HootOut.PostgreSQL.Helpers;
using System.Data.Common;

namespace HootOut.PostgreSQL.Repositories.ChatServers
{
    public sealed class ServerInvitationRepository : IServerInvitationRepository
    {
        IPersistenceProvider provider;

        public ServerInvitationRepository(IPersistenceProvider provider)
        {
            this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
        }

        private const string serverInvitationColumns =
            """ invitation."Id", invitation."ChatServerId", invitation."InvitedBy", invitation."UserId", invitation."Status", invitation."CreatedAt", invitation."ModifiedAt" """;

        private Dictionary<string, string> serverInvitationsSortColumns = new()
        {
            { "createdat", """m."CreatedAt" """ },
            { "status", """ m."Status" """ },
            { "username", """ lower(u."Username") COLLATE "es-x-icu" """ }
        };

        private Dictionary<string, string> userInvitationsSortColumns = new()
        {
            { "createdat", """m."CreatedAt" """ },
            { "status", """ m."Status" """ },
            { "servername", """ lower(s."Name") COLLATE "es-x-icu" """ },
            { "invitedby", """ lower(u."Username") COLLATE "es-x-icu" """ }
        };

        public async Task<PageResult<ServerInvitationDto>> GetServerInvitationDtosAsync(Guid serverId, PageRequest request, CancellationToken ct = default)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            if (!serverInvitationsSortColumns.TryGetValue(request.SortBy?.ToLowerInvariant() ?? "", out var sort))
            {
                sort = serverInvitationsSortColumns["createdat"];
            }

            var invitationsFrom = """
                FROM "HootOut"."ServerInvitation" m 
                INNER JOIN "HootOut"."UserInfo" u
                    ON m."UserId" = u."Id"
                INNER JOIN "HootOut"."ChatServer" s 
                    ON s."Id" = m."ChatServerId" 
                """;

            var search = request.Search != null ? """ AND u."Username" ILIKE '%' || @Search || '%' """ : "";

            var invitationsWhere = $""" WHERE m."ChatServerId" = @ServerId {search}""";

            var sql = $"""
                SELECT 
                    m."Id",
                    m."UserId",
                    m."Status",
                    m."ChatServerId",
                    u."Username",
                    s."Name" as ServerName,
                    m."CreatedAt",
                    m."ModifiedAt"
                    {invitationsFrom}
                    {invitationsWhere}
                    {PaginatedQueryHelper.CursorFilter(invitationsFrom, sort, request)}
                    {PaginatedQueryHelper.OrderBy(sort, request)}
                    LIMIT @Take;

                    SELECT COUNT(*)
                    {invitationsFrom}
                    {invitationsWhere};
                """;

            using var multi = await conn.QueryMultipleAsync(new CommandDefinition(sql, new
            {
                ServerId = serverId,
                Search = request.Search,
                request.Next,
                Take = request.Size + 1,
            }, cancellationToken: ct));

            var invitations = (await multi.ReadAsync<ServerInvitationDto>()).ToList();
            var total = await multi.ReadSingleAsync<int>();

            return PaginatedQueryHelper.ToPage(invitations, request, x => x.Id, total);
        }

        public async Task<PageResult<ServerInvitationDto>> GetUserServerInvitationDtosAsync(Guid userId, PageRequest request, CancellationToken ct = default)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            if (!userInvitationsSortColumns.TryGetValue(request.SortBy?.ToLowerInvariant() ?? "", out var sort))
            {
                sort = userInvitationsSortColumns["createdat"];
            }

            var invitationsFrom = """
                FROM "HootOut"."ServerInvitation" m 
                INNER JOIN "HootOut"."UserInfo" u
                    ON m."InvitedBy" = u."Id"
                INNER JOIN "HootOut"."ChatServer" s 
                    ON s."Id" = m."ChatServerId" AND s."Deleted" = FALSE
                """;

            var search = request.Search != null ? """ AND s."Name" ILIKE '%' || @Search || '%' """ : "";

            var invitationsWhere = $""" WHERE m."UserId" = @UserId AND m."Status" = @Pending {search}""";

            var sql = $"""
                SELECT 
                    m."Id",
                    m."UserId",
                    m."Status",
                    m."ChatServerId",
                    u."Username",
                    s."Name" as ServerName,
                    m."CreatedAt",
                    m."ModifiedAt"
                    {invitationsFrom}
                    {invitationsWhere}
                    {PaginatedQueryHelper.CursorFilter(invitationsFrom, sort, request)}
                    {PaginatedQueryHelper.OrderBy(sort, request)}
                    LIMIT @Take;

                    SELECT COUNT(*)
                    {invitationsFrom}
                    {invitationsWhere};
                """; 

            using var multi = await conn.QueryMultipleAsync(new CommandDefinition(sql, new
            {
                UserId = userId,
                Pending = InvitationStatus.Pending,
                Search = request.Search,
                request.Next,
                Take = request.Size + 1,
            }, cancellationToken: ct));

            var invitations = (await multi.ReadAsync<ServerInvitationDto>()).ToList();
            var total = await multi.ReadSingleAsync<int>();

            return PaginatedQueryHelper.ToPage(invitations, request, x => x.Id, total);
        }

        public async Task<ServerInvitation?> GetServerInvitationByIdAsync(Guid invitationId, CancellationToken ct = default)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);
            return (await conn.QueryAsync<ServerInvitation?>(new CommandDefinition($"""
                SELECT 
                    {serverInvitationColumns}
                FROM "HootOut"."ServerInvitation" invitation
                WHERE invitation."Id" = @Id 
                """,
               new { Id = invitationId },
            cancellationToken: ct)))
            .FirstOrDefault();
        }

        public async Task<ServerInvitation?> GetPendingServerInvitationAsync(Guid serverId, Guid userId, CancellationToken ct = default)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.QuerySingleOrDefaultAsync<ServerInvitation?>(new CommandDefinition($"""
                SELECT
                    {serverInvitationColumns}
                FROM "HootOut"."ServerInvitation" invitation
                WHERE invitation."ChatServerId" = @ServerId
                  AND invitation."UserId" = @UserId
                  AND invitation."Status" = @Pending
                """,
                new { ServerId = serverId, UserId = userId, Pending = InvitationStatus.Pending },
            cancellationToken: ct));
        }

        public async Task<Guid?> AcceptServerInvitationAsync(ServerInvitation invitation, DbTransaction tx, CancellationToken ct = default)
        {
            // FOR UPDATE locks the invitation so two concurrent accepts cannot both succeed.
            // The invitation is only marked as accepted when the member row is actually inserted.
            const string sql = """
        WITH pending AS (
            SELECT "Id", "ChatServerId", "UserId"
            FROM "HootOut"."ServerInvitation"
            WHERE "Id" = @InvitationId
              AND "UserId" = @UserId
              AND "Status" = @Pending
            FOR UPDATE
        ),
        inserted AS (
            INSERT INTO "HootOut"."ServerMember" ("Id", "ChatServerId", "UserId", "InvitationId", "CreatedAt", "ModifiedAt")
            SELECT @NewMemberId, "ChatServerId", "UserId", "Id", @Now, @Now
            FROM pending
            ON CONFLICT ("ChatServerId", "UserId") WHERE "Deleted" = FALSE DO NOTHING
            RETURNING "Id", "InvitationId"
        ),
        accepted AS (
            UPDATE "HootOut"."ServerInvitation"
            SET "Status" = @Accepted,
                "ModifiedAt" = @Now
            WHERE "Id" IN (SELECT "InvitationId" FROM inserted)
        )
        SELECT "Id" FROM inserted;
        """;

            return await tx.Connection!.ExecuteScalarAsync<Guid?>(new CommandDefinition(sql, new
            {
                Accepted = InvitationStatus.Accepted,
                Pending = InvitationStatus.Pending,
                NewMemberId = Guid.CreateVersion7(),
                UserId = invitation.UserId,
                InvitationId = invitation.Id,
                Now = DateTime.UtcNow
            }, tx, cancellationToken: ct));
        }
    }
}
