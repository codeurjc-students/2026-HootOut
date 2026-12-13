using Dapper;
using HootOut.ChatMessages.Entities;
using HootOut.CommonDomain.Persistence;
using HootOut.Contracts.Common.Saver;

namespace HootOut.PostgreSQL.Savers.ChatMessages
{
    public class ChatMessageStickerSaver : ISaver<ChatMessageSticker>
    {
        private readonly IPersistenceProvider provider;

        public ChatMessageStickerSaver(IPersistenceProvider provider)
        {
            this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
        }

        public async Task SaveAsync(ChatMessageSticker item, CancellationToken ct = default)
        {
            await using var conn = await provider.OpenConnectionAsync(ct);
            try
            {
                await conn.ExecuteAsync(new CommandDefinition(
                    """
                    INSERT INTO "HootOut"."ChatMessageSticker" ("Id", "MessageId", "StickerId", "CreatedAt", "ModifiedAt")
                    VALUES (@Id, @MessageId, @StickerId, @CreatedAt, @ModifiedAt)
                    """, item, cancellationToken: ct));
            }
            catch (Exception ex)
            {
                var msg = $"Error while trying to save the sticker of the message {item.MessageId}";
                throw new Exception(msg, ex);
            }
        }
    }
}
