using Dapper;
using HootOut.CommonDomain.Persistence;
using HootOut.Contracts.ChatServers.Dtos;
using HootOut.Contracts.Common;
using HootOut.Contracts.Common.Dto;
using HootOut.Contracts.Common.Saver;
using HootOut.Contracts.Permissions.Dtos;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Permissions.Entities;
using HootOut.Permissions.Repositories;
using HootOut.PostgreSQL.Helpers;
using System.Data.Common;

namespace HootOut.PostgreSQL.Repositories.Permissions
{
    public sealed class PermissionsRepository : IPermissionsRepository
    {
        private readonly IPersistenceProvider provider;

        public PermissionsRepository(IPersistenceProvider provider)
        {
            this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
        }

        private const string serverRoleColumns =
        """ m."Id", m."Name", m."ChatServerId", m."Type", m."CreatedAt", m."ModifiedAt" """;

        private const string rolePermissionColumns =
        """ m."Id", m."ServerRoleId", m."Permission", m."CreatedAt", m."ModifiedAt" """;
        private const string memberRoleColumns =
        """ m."Id", m."ServerRoleId", m."ServerMemberId" , m."CreatedAt", m."ModifiedAt" """;

        private Dictionary<string, string> serverRolesSortColumns = new()
        {
            { "createdat", """m."CreatedAt" """ },
            { "type", """ m."Type" """ },
            { "name", """ lower(m."Name") COLLATE "es-x-icu" """ },
        };

        private Dictionary<string, string> memberRoleSortColumns = new()
        {
            { "createdat", """ m."CreatedAt" """ },
            { "username", """ lower(u."Username") COLLATE "es-x-icu" """ }
        };

        // Used by GetMembersNotInRoleAsync, where m is the ServerMember
        private Dictionary<string, string> serverMemberSortColumns = new()
        {
            { "createdat", """ m."CreatedAt" """ },
            { "username", """ lower(u."Username") COLLATE "es-x-icu" """ }
        };

        public async Task<ServerRoleDto?> GetServerRoleByServerIdAndName(Guid serverId, string name, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.QuerySingleOrDefaultAsync<ServerRoleDto?>(new CommandDefinition(
                $"""
                SELECT {serverRoleColumns} 
                FROM "HootOut"."ServerRole" m
                WHERE lower(m."Name") = lower(@Name) AND m."ChatServerId" = @ChatServerId AND m."Deleted" = FALSE;
                """,
                new { Name = name, ChatServerId = serverId }, cancellationToken: ct));
        }

        public async Task<ServerRole?> GetServerRoleByIdAsync(Guid serverId, Guid roleId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.QuerySingleOrDefaultAsync<ServerRole?>(new CommandDefinition(
               $"""
                SELECT {serverRoleColumns}
                FROM "HootOut"."ServerRole" m 
                WHERE m."Id" = @RoleId AND m."ChatServerId" = @ChatServerId AND m."Deleted" = FALSE;
                """,
               new { RoleId = roleId, ChatServerId = serverId }, cancellationToken: ct));
        }

        public async Task<PageResult<ServerRoleDto>> GetServerRolesAsync(PageRequest request, Guid serverId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            if (!serverRolesSortColumns.TryGetValue(request.SortBy?.ToLowerInvariant() ?? "", out var sort))
            {
                sort = serverRolesSortColumns["createdat"];
            }

            var serverRolesFrom = """ FROM "HootOut"."ServerRole" m """;

            var search = request.Search != null ? """ AND m."Name" ILIKE '%' || @Search || '%' """ : "";

            var serverRolesWhere = $""" WHERE m."ChatServerId" = @ChatServerId AND m."Deleted" = FALSE {search}""";

            var sql = $"""
                SELECT 
                    {serverRoleColumns}
                    {serverRolesFrom}
                    {serverRolesWhere}
                    {PaginatedQueryHelper.CursorFilter(serverRolesFrom, sort, request)}
                    {PaginatedQueryHelper.OrderBy(sort, request)}
                    LIMIT @Take;

                    SELECT COUNT(*)
                    {serverRolesFrom}
                    {serverRolesWhere};
                """;

            using var multi = await conn.QueryMultipleAsync(new CommandDefinition(sql, new
            {
                ChatServerId = serverId,
                Search = request.Search,
                request.Next,
                Take = request.Size + 1,
            }, cancellationToken: ct));

            var roles = (await multi.ReadAsync<ServerRoleDto>()).ToList();
            var total = await multi.ReadSingleAsync<int>();

            return PaginatedQueryHelper.ToPage(roles, request, x => x.Id, total);
        }

        public async Task<IEnumerable<ServerPermissionType>> GetUserPermissionsInServerAsync(Guid serverId, Guid userId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.QueryAsync<ServerPermissionType>(new CommandDefinition(
                $"""
                SELECT DISTINCT m."Permission"
                FROM "HootOut"."RolePermission" m
                INNER JOIN "HootOut"."ServerRole" role
                    ON m."ServerRoleId" = role."Id" AND role."ChatServerId" = @ChatServerId AND role."Deleted" = FALSE
                INNER JOIN "HootOut"."MemberRole" mr
                    ON mr."ServerRoleId" = role."Id" AND mr."Deleted" = FALSE
                INNER JOIN "HootOut"."ServerMember" member
                   ON member."Id" = mr."ServerMemberId" AND member."ChatServerId" = @ChatServerId AND member."UserId" = @UserId AND member."Deleted" = FALSE;
                """,
                new { ChatServerId = serverId, UserId = userId }, cancellationToken: ct)) ?? [];
        }

        public async Task<IEnumerable<RolePermissionDto>> GetRolePermissionsByIdAsync(Guid roleId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.QueryAsync<RolePermissionDto>(new CommandDefinition(
                $"""
                SELECT {rolePermissionColumns}
                FROM "HootOut"."RolePermission" m
                INNER JOIN "HootOut"."ServerRole" role
                    ON m."ServerRoleId" = role."Id" AND role."Id" = @RoleId AND role."Deleted" = FALSE;
                """,
                new { RoleId = roleId }, cancellationToken: ct)) ?? [];
        }

        public async Task UpdateRolePermissionsAsync(Guid roleId, IEnumerable<ServerPermissionType> addPermissions, IEnumerable<ServerPermissionType> removePermissions, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);

            var addPermissionsEntities = addPermissions.Select(x =>
            {
                var permission = Persistable.CreateNew<RolePermission>();
                permission.Permission = x;
                permission.ServerRoleId = roleId;
                return permission;
            }).ToList();

            // Add permissions

            await conn.ExecuteAsync(new CommandDefinition(
               """
                INSERT INTO "HootOut"."RolePermission" ("Id", "Permission", "ServerRoleId", "CreatedAt", "ModifiedAt")
                VALUES (@Id, @Permission, @ServerRoleId, @CreatedAt, @ModifiedAt);
                """,
               addPermissionsEntities, tx, cancellationToken: ct));

            // Remove permissions

            var numericPermissions = removePermissions.Select(x => (short)x).ToArray();

            await conn.ExecuteAsync(new CommandDefinition(
               """
                DELETE FROM "HootOut"."RolePermission" m
                WHERE m."ServerRoleId" = @RoleId AND m."Permission" = ANY(@RemovePermissions);
                """,
               new { RoleId = roleId, RemovePermissions = numericPermissions }, tx, cancellationToken: ct));

            // Commit transactions

            await tx.CommitAsync(ct);
        }

        public async Task<bool> IsUserAServerAdmin(Guid serverId, Guid userId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            // A user is Admin of a server when it is an active member of that server and:
            //  - it is the owner of the server (the owner is always Admin), or
            //  - it has the Admin role OF THAT SAME SERVER (role."ChatServerId" = @ChatServerId).
            // Without the server filter on the role, an Admin role of another server would count here.
            return await conn.ExecuteScalarAsync<bool>(new CommandDefinition(
                """
                SELECT EXISTS (
                    SELECT 1
                    FROM "HootOut"."ServerMember" member
                    INNER JOIN "HootOut"."ChatServer" s
                        ON s."Id" = member."ChatServerId" AND s."Deleted" = FALSE
                    WHERE member."ChatServerId" = @ChatServerId
                      AND member."UserId" = @UserId
                      AND member."Deleted" = FALSE
                      AND (
                            s."OwnerId" = member."UserId"
                            OR EXISTS (
                                SELECT 1
                                FROM "HootOut"."MemberRole" mr
                                INNER JOIN "HootOut"."ServerRole" role
                                    ON role."Id" = mr."ServerRoleId"
                                   AND role."ChatServerId" = @ChatServerId
                                   AND role."Type" = @AdminType
                                   AND role."Deleted" = FALSE
                                WHERE mr."ServerMemberId" = member."Id" AND mr."Deleted" = FALSE
                            )
                      )
                );
                """, new { ChatServerId = serverId, UserId = userId, AdminType = ServerRoleType.Admin }, cancellationToken: ct));
        }

        public async Task<bool> IsActiveServerMemberAsync(Guid serverId, Guid serverMemberId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.ExecuteScalarAsync<bool>(new CommandDefinition(
                """
                SELECT EXISTS (
                    SELECT 1
                    FROM "HootOut"."ServerMember" m
                    WHERE m."Id" = @ServerMemberId AND m."ChatServerId" = @ChatServerId AND m."Deleted" = FALSE
                );
                """, new { ChatServerId = serverId, ServerMemberId = serverMemberId }, cancellationToken: ct));
        }

        public async Task<bool> IsServerOwnerMemberAsync(Guid serverId, Guid serverMemberId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.ExecuteScalarAsync<bool>(new CommandDefinition(
                """
                SELECT EXISTS (
                    SELECT 1
                    FROM "HootOut"."ServerMember" m
                    INNER JOIN "HootOut"."ChatServer" s
                        ON s."Id" = m."ChatServerId" AND s."OwnerId" = m."UserId"
                    WHERE m."Id" = @ServerMemberId AND m."ChatServerId" = @ChatServerId
                );
                """, new { ChatServerId = serverId, ServerMemberId = serverMemberId }, cancellationToken: ct));
        }

        public async Task RemoveMemberFromAllRolesAsync(Guid serverMemberId, DbTransaction tx, CancellationToken ct)
        {
            await tx.Connection!.ExecuteAsync(new CommandDefinition(
                """
                UPDATE "HootOut"."MemberRole"
                SET
                    "Deleted" = TRUE,
                    "ModifiedAt" = @ModifiedAt
                WHERE "ServerMemberId" = @ServerMemberId AND "Deleted" = FALSE;
                """, new { ServerMemberId = serverMemberId, ModifiedAt = DateTime.UtcNow }, tx, cancellationToken: ct));
        }

        public async Task<MemberRole?> GetMemberRoleByMemberId(Guid roleId, Guid memberId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.QueryFirstOrDefaultAsync<MemberRole?>(new CommandDefinition(
                $"""
                SELECT {memberRoleColumns}
                FROM "HootOut"."MemberRole" m
                WHERE m."ServerRoleId" = @RoleId AND m."ServerMemberId" = @MemberId AND m."Deleted" = FALSE;
                """,
                new { RoleId = roleId, MemberId = memberId }, cancellationToken: ct));
        }

        public async Task<ServerRole?> GetServerDefaultRoleAsync(Guid serverId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.QueryFirstOrDefaultAsync<ServerRole?>(new CommandDefinition(
                $"""
                SELECT {serverRoleColumns}
                FROM "HootOut"."ServerRole" m
                WHERE m."ChatServerId" = @ServerId AND m."Type" = @DefaultType AND m."Deleted" = FALSE;
                """,
                new { ServerId = serverId, DefaultType = ServerRoleType.Default }, cancellationToken: ct));
        }

        public async Task<PageResult<MemberRoleDto>> GetMembersInRoleAsync(PageRequest request, Guid serverId, Guid roleId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            if (!memberRoleSortColumns.TryGetValue(request.SortBy?.ToLowerInvariant() ?? "", out var sort))
            {
                sort = memberRoleSortColumns["createdat"];
            }

            var memberRolesFrom = """
                 FROM "HootOut"."MemberRole" m
                 INNER JOIN "HootOut"."ServerRole" r
                    ON m."ServerRoleId" = r."Id" AND r."ChatServerId" = @ServerId AND r."Deleted" = FALSE
                 INNER JOIN "HootOut"."ServerMember" member 
                    ON m."ServerMemberId" = member."Id" AND member."ChatServerId" = r."ChatServerId" AND member."Deleted" = FALSE
                 INNER JOIN "HootOut"."UserInfo" u 
                    ON member."UserId" = u."Id"
                 LEFT JOIN "HootOut"."MediaFile" mf
                    ON u."ProfilePictureId" = mf."Id"
                """;

            var search = request.Search != null ? """ AND u."Username" ILIKE '%' || @Search || '%' """ : "";

            var memberRolesWhere = $""" WHERE m."ServerRoleId" = @RoleId AND m."Deleted" = FALSE {search} """;

            var sql = $"""
                SELECT 
                    {memberRoleColumns},
                    u."Id" as UserId,
                    u."Username",
                    mf."Id" as MediaFileId,
                    mf."FileName",
                    mf."ContentType"
                    {memberRolesFrom}
                    {memberRolesWhere}
                    {PaginatedQueryHelper.CursorFilter(memberRolesFrom, sort, request)}
                    {PaginatedQueryHelper.OrderBy(sort, request)}
                    LIMIT @Take;

                    SELECT COUNT(*)
                    {memberRolesFrom}
                    {memberRolesWhere};
                """;

            using var multi = await conn.QueryMultipleAsync(new CommandDefinition(sql, new
            {
                RoleId = roleId,
                ServerId = serverId,
                Search = request.Search,
                request.Next,
                Take = request.Size + 1,
            }, cancellationToken: ct));

            var members = multi.Read<MemberRoleDto, PictureDto?, MemberRoleDto>((member, picture) =>
            {
                if (picture != null) member.ProfilePicture = picture;
                return member;
            }, splitOn: "MediaFileId").ToList();

            var total = await multi.ReadSingleAsync<int>();

            return PaginatedQueryHelper.ToPage(members, request, x => x.Id, total);
        }

        public async Task<PageResult<ServerMemberDto>> GetMembersNotInRoleAsync(PageRequest request, Guid serverId, Guid roleId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            if (!serverMemberSortColumns.TryGetValue(request.SortBy?.ToLowerInvariant() ?? "", out var sort))
            {
                sort = serverMemberSortColumns["createdat"];
            }

            var memberRolesFrom = """ 
                 FROM "HootOut"."ServerMember" m
                 JOIN "HootOut"."UserInfo" u 
                    ON u."Id" = m."UserId"
                LEFT JOIN "HootOut"."MediaFile" mf
                    ON u."ProfilePictureId" = mf."Id"
                """;

            var search = request.Search != null ? """ AND u."Username" ILIKE '%' || @Search || '%' """ : "";

            var memberRolesWhere = $"""
                WHERE m."ChatServerId" = @ServerId {search} AND m."Deleted" = false
                AND NOT EXISTS (
                        SELECT 1
                        FROM "HootOut"."MemberRole" mr
                        WHERE mr."ServerMemberId" = m."Id"
                        AND mr."ServerRoleId"   = @RoleId
                        AND mr."Deleted" = false
                ) 
                """;

            var sql = $"""
                SELECT 
                    m."Id",
                    m."UserId",
                    u."Username",
                    mf."Id" as MediaFileId,
                    mf."FileName",
                    mf."ContentType"
                    {memberRolesFrom}
                    {memberRolesWhere}
                    {PaginatedQueryHelper.CursorFilter(memberRolesFrom, sort, request)}
                    {PaginatedQueryHelper.OrderBy(sort, request)}
                    LIMIT @Take;

                    SELECT COUNT(*)
                    {memberRolesFrom}
                    {memberRolesWhere};
                """;

            using var multi = await conn.QueryMultipleAsync(new CommandDefinition(sql, new
            {
                RoleId = roleId,
                ServerId = serverId,
                Search = request.Search,
                request.Next,
                Take = request.Size + 1,
            }, cancellationToken: ct));

            var members = multi.Read<ServerMemberDto, PictureDto?, ServerMemberDto>((member, picture) =>
            {
                if (picture != null) member.ProfilePicture = picture;
                return member;
            }, splitOn: "MediaFileId").ToList();

            var total = await multi.ReadSingleAsync<int>();

            return PaginatedQueryHelper.ToPage(members, request, x => x.Id, total);
        }
    }
}