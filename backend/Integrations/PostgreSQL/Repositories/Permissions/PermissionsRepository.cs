using Dapper;
using HootOut.CommonDomain.Persistence;
using HootOut.Contracts.Common;
using HootOut.Contracts.Common.Enums;
using HootOut.Contracts.Common.Saver;
using HootOut.Contracts.Friends.Dtos;
using HootOut.Contracts.Permissions.Dtos;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Contracts.Permissions.Requests;
using HootOut.Permissions.Entities;
using HootOut.Permissions.Repositories;
using HootOut.PostgreSQL.Helpers;
using HootOut.Users.Entities;
using System;
using System.Collections.Generic;
using System.Text;
using System.Xml.Linq;

namespace HootOut.PostgreSQL.Repositories.Permissions
{
    public sealed class PermissionsRepository : IPermissionsRepository
    {
        private readonly IPersistenceProvider provider;

        public PermissionsRepository(IPersistenceProvider provider)
        {
            this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
        }

        private const string ServerRoleColumns =
        """ m."Id", m."Name", m."Type", m."CreatedAt", m."ModifiedAt" """;

        private const string RolePermissionColumns =
        """ m."Id", m."ServerRoleId", m."Permission", m."CreatedAt", m."ModifiedAt" """;
        private const string MemberRoleColumns =
        """ m."Id", m."ServerRoleId", m."ServerMemberId" , m."CreatedAt", m."ModifiedAt" """;

        private Dictionary<string, string> serverRolesSortColumns = new()
        {
            { "createdat", """m."CreatedAt" """ },
            { "type", """ m."Type" """ },
            { "name", """ lower(u."Name") COLLATE "es-x-icu" """ },
        };

        public async Task<ServerRoleDto?> GetServerRoleByServerIdAndName(Guid serverId, string name, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.QuerySingleOrDefaultAsync<ServerRoleDto?>(new CommandDefinition(
                $"""
                SELECT {ServerRoleColumns} 
                FROM "HootOut"."ServerRole" m
                WHERE lower(m."Name") = lower(@Name) AND m."ChatServerId" = @ChatServerId AND m."Deleted" = FALSE
                """,
                new { Name = name, ChatServerId = serverId }, cancellationToken: ct));
        }

        public async Task<ServerRole?> GetServerRoleByIdAsync(Guid serverId, Guid roleId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.QuerySingleOrDefaultAsync<ServerRole?>(new CommandDefinition(
               $"""
                SELECT {ServerRoleColumns}
                FROM "HootOut"."ServerRole" m 
                WHERE m."Id" = @RoleId AND m."ChatServerId" = @ChatServerId AND m."Deleted" = FALSE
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

            var serverRolesFrom = """
                FROM "HootOut"."ServerRoles" m
                """;

            var serverRolesWhere = """ WHERE m."ChatServerId" = @ChatServerId AND m."Deleted" = FALSE """;

            var sql = $"""
                SELECT 
                    {ServerRoleColumns}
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
                request.Next,
                Take = request.Size + 1,
            }, cancellationToken: ct));

            var invitations = (await multi.ReadAsync<ServerRoleDto>()).ToList();
            var total = await multi.ReadSingleAsync<int>();

            return PaginatedQueryHelper.ToPage(invitations, request, x => x.Id, total);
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
                INNER JOIN "HootOut"."ServerMember" member
                    ON member."Id" = role."ServerMemberId" AND m."Id" = m."ServerMemberId" AND m."UserId" = @UserId AND member."Deleted" = FALSE
                """,
                new { ChatServerId = serverId, UserId = userId }, cancellationToken: ct)) ?? [];
        }

        public async Task<IEnumerable<RolePermissionDto>> GetRolePermissionsByIdAsync(Guid roleId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.QueryAsync<RolePermissionDto>(new CommandDefinition(
                $"""
                SELECT {RolePermissionColumns}
                FROM "HootOut"."RolePermission" m
                INNER JOIN "HootOut"."ServerRole" role
                    ON m."ServerRoleId" = role."Id" AND role."Id" = @RoleId AND role."Deleted" = FALSE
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
                INSERT INTO "HootOut"."RolePermission" ("Id", "Permission", "RolePermissionId", "CreatedAt", "ModifiedAt")
                VALUES (@Id, @Permission, @RolePermissionId, @CreatedAt, @ModifiedAt)
                """,
               addPermissionsEntities, tx, cancellationToken: ct));

            // Remove permissions

            await conn.ExecuteAsync(new CommandDefinition(
               """
                DELETE FROM "HootOut"."RolePermission" m
                WHERE m."RoleId" = @RoleId AND m."Permission" IN @RemovePermissions
                """,
               new { RoleId = roleId }, tx, cancellationToken: ct));

            // Commit transactions

            await tx.CommitAsync(ct);
        }

        public async Task<bool> IsUserAServerAdmin(Guid serverId, Guid userId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            var rows = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                """
                SELECT COUNT(m."Id")
                FROM "HootOut"."MemberRole" m
                INNER JOIN "HootOut"."ServerMember" member
                    ON member."ChatServerId" = @ServerId AND member."Id" = m."ServerMemberId" AND member."UserId" = @UserId AND member."Deleted" = FALSE
                INNER JOIN "HootOut"."ServerRole" role
                    ON m."ServerRoleId" = role."Id" AND role."Type" = @AdminType AND role."Deleted" = FALSE
                """, new { ChatServerId = serverId, UserId = userId, AdminType = ServerRoleType.Admin }, cancellationToken: ct));
            return rows > 0;
        }

        public async Task<MemberRole?> GetMemberRoleByMemberId(Guid roleId, Guid memberId, CancellationToken ct)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);

            return await conn.QueryFirstOrDefaultAsync<MemberRole?>(new CommandDefinition(
                $"""
                SELECT {MemberRoleColumns}
                FROM "HootOut"."MemberRole" m
                WHERE m."ServerRoleId" = @RoleId AND m."ServerMemberId" = @MemberId AND m."Deleted" = FALSE
                """,
                new { RoleId = roleId, MemberId = memberId }, cancellationToken: ct));
        }
    }
}
