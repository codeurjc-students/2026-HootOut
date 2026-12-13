using HootOut.Contracts.MediaFile.Dtos;
using HootOut.Contracts.ServerEmojis.Dtos;
using HootOut.ServerEmojis.Entities;

namespace HootOut.ServerEmojis.Mappers
{
    public static class ServerEmojiToDto
    {
        public static ServerEmojiDto ToDto(this ServerEmoji emoji, MediaFileDto mediaFile)
        {
            return new ServerEmojiDto
            {
                Id = emoji.Id,
                Name = emoji.Name,
                ChatServerId = emoji.ChatServerId,
                CreatorId = emoji.CreatorId,
                MediaFileId = emoji.MediaFileId,
                FileName = mediaFile.FileName,
                ContentType = mediaFile.ContentType,
                CreatedAt = emoji.CreatedAt,
                ModifiedAt = emoji.ModifiedAt,
            };
        }
    }
}
