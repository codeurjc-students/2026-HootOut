using Dapper;
using HootOut.ChatServers.Entities;
using HootOut.CommonDomain.Persistence;
using HootOut.Contracts.Common.Saver;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Permissions.Entities;
using System.Data.Common;

namespace HootOut.PostgreSQL.Savers.ChatServers
{
    public sealed class ChatServerSaver : ISaver<ChatServer>
    {
        private readonly IPersistenceProvider provider;
        private readonly ISaver<ServerRole> roleSaver;
        private readonly ISaver<MemberRole> memberRoleSaver;
        private readonly ISaver<RolePermission> permissionSaver; 

        public ChatServerSaver(
            IPersistenceProvider provider, 
            ISaver<ServerRole> roleSaver, 
            ISaver<MemberRole> memberRoleSaver,
            ISaver<RolePermission> permissionSaver)
        {
            this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
            this.roleSaver = roleSaver ?? throw new ArgumentNullException(nameof(roleSaver));
            this.memberRoleSaver = memberRoleSaver ?? throw new ArgumentNullException(nameof(memberRoleSaver));
            this.permissionSaver = permissionSaver ?? throw new ArgumentNullException(nameof(permissionSaver));
        }

        private const string addChatServer = """
            INSERT INTO "HootOut"."ChatServer" ("Id", "Name", "Description", "OwnerId", "ProfilePictureId", "CreatedAt", "ModifiedAt") 
            VALUES (@Id, @Name, @Description, @OwnerId, @ProfilePictureId, @CreatedAt, @ModifiedAt)
        """;

        public async Task SaveAsync(ChatServer item, CancellationToken ct = default)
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
                var msg = $"Error while trying to save the chat server {item.Id}";
                throw new Exception(msg, ex);
            }
        }

        public async Task SaveAsync(ChatServer item, DbTransaction tx, CancellationToken ct = default)
        {
            await tx.Connection!.ExecuteAsync(
                   new CommandDefinition(addChatServer, new
                   {
                       item.Id,
                       item.Name,
                       item.Description,
                       item.OwnerId,
                       item.ProfilePictureId,
                       item.CreatedAt,
                       item.ModifiedAt

                   }, tx, cancellationToken: ct));
        }
    }
}
