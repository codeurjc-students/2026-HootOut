using FluentValidation;
using FluentValidation.Results;
using HootOut.CommonDomain.FileStorage;
using HootOut.Contracts.ChatServers.Services;
using HootOut.Contracts.Common.Saver;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Contracts.Permissions.Services;
using HootOut.Contracts.ServerEmojis;
using HootOut.Contracts.ServerEmojis.Dtos;
using HootOut.Contracts.ServerEmojis.Requests;
using HootOut.Contracts.ServerEmojis.Services;
using HootOut.ServerEmojis.Entities;
using HootOut.ServerEmojis.Mappers;
using HootOut.ServerEmojis.Repositories;

namespace HootOut.ServerEmojis.Services
{
    public class ServerEmojiService : IServerEmojiService
    {
        private readonly ISaver<ServerEmoji> serverEmojiSaver;
        private readonly IServerEmojiRepository serverEmojiRepository;
        private readonly IPermissionsService permissionsService;
        private readonly IChatServerService chatServerService;
        private readonly IMediaUrlService mediaUrlService;

        public ServerEmojiService(
            ISaver<ServerEmoji> serverEmojiSaver,
            IServerEmojiRepository serverEmojiRepository,
            IPermissionsService permissionsService,
            IChatServerService chatServerService,
            IMediaUrlService mediaUrlService)
        {
            this.serverEmojiSaver = serverEmojiSaver ?? throw new ArgumentNullException(nameof(serverEmojiSaver));
            this.serverEmojiRepository = serverEmojiRepository ?? throw new ArgumentNullException(nameof(serverEmojiRepository));
            this.permissionsService = permissionsService ?? throw new ArgumentNullException(nameof(permissionsService));
            this.chatServerService = chatServerService ?? throw new ArgumentNullException(nameof(chatServerService));
            this.mediaUrlService = mediaUrlService ?? throw new ArgumentNullException(nameof(mediaUrlService));
        }

        public async Task<IEnumerable<ServerEmojiDto>> GetServerEmojisAsync(Guid serverId, Guid userId, CancellationToken ct)
        {
            await chatServerService.ValidateUserIsServerMemberAsync(serverId, userId, ct);

            var emojis = (await serverEmojiRepository.GetServerEmojisAsync(serverId, ct)).ToList();
            foreach (var emoji in emojis)
            {
                await SetUrlAsync(emoji);
            }

            return emojis;
        }

        public async Task<ServerEmojiDto> CreateServerEmojiAsync(CreateServerEmojiRequest request, Guid serverId, Guid userId, CancellationToken ct)
        {
            ArgumentNullException.ThrowIfNull(request);
            request.Validate();

            await permissionsService.ValidateUserHasPermissionAsync(serverId, userId, ServerPermissionType.ManageEmojis, ct);

            await ValidateNameIsFreeAsync(serverId, request.Name, null, ct);

            var count = await serverEmojiRepository.CountServerEmojisAsync(serverId, ct);
            if (count >= ServerEmojiLimits.MaxEmojisPerServer)
            {
                throw Invalid("Emojis", $"The server already has {ServerEmojiLimits.MaxEmojisPerServer} emojis");
            }

            var mediaFile = await serverEmojiRepository.GetMediaFileAsync(request.MediaFileId, ct);
            if (mediaFile == null || mediaFile.OwnerId != userId)
            {
                throw Invalid("MediaFileId", "The image cannot be found");
            }
            if (!ServerEmojiLimits.AllowedContentTypes.Contains(mediaFile.ContentType))
            {
                throw Invalid("MediaFileId", "The image must be a PNG, GIF, WEBP or JPEG");
            }
            if (mediaFile.BytesSize > ServerEmojiLimits.MaxEmojiBytes)
            {
                throw Invalid("MediaFileId", $"The image cannot be larger than {ServerEmojiLimits.MaxEmojiBytes / 1024} KB");
            }

            var emoji = Persistable.CreateNew<ServerEmoji>();
            emoji.Name = request.Name;
            emoji.ChatServerId = serverId;
            emoji.MediaFileId = mediaFile.Id;
            emoji.CreatorId = userId;

            await serverEmojiSaver.SaveAsync(emoji, ct);

            var dto = emoji.ToDto(mediaFile);
            await SetUrlAsync(dto);
            return dto;
        }

        public async Task<ServerEmojiDto> UpdateServerEmojiAsync(UpdateServerEmojiRequest request, Guid serverId, Guid emojiId, Guid userId, CancellationToken ct)
        {
            ArgumentNullException.ThrowIfNull(request);
            request.Validate();

            await permissionsService.ValidateUserHasPermissionAsync(serverId, userId, ServerPermissionType.ManageEmojis, ct);

            var emoji = await serverEmojiRepository.GetServerEmojiByIdAsync(serverId, emojiId, ct)
                ?? throw Invalid("Emoji", "The emoji cannot be found");

            await ValidateNameIsFreeAsync(serverId, request.Name, emoji.Id, ct);

            emoji.Name = request.Name;
            emoji.ModifiedAt = DateTime.UtcNow;
            await serverEmojiSaver.SaveAsync(emoji, ct);

            var dto = await serverEmojiRepository.GetServerEmojiDtoByIdAsync(serverId, emojiId, ct)
                ?? throw Invalid("Emoji", "The emoji cannot be found");
            await SetUrlAsync(dto);
            return dto;
        }

        public async Task DeleteServerEmojiAsync(Guid serverId, Guid emojiId, Guid userId, CancellationToken ct)
        {
            await permissionsService.ValidateUserHasPermissionAsync(serverId, userId, ServerPermissionType.ManageEmojis, ct);

            var emoji = await serverEmojiRepository.GetServerEmojiByIdAsync(serverId, emojiId, ct)
                ?? throw Invalid("Emoji", "The emoji cannot be found");

            await serverEmojiSaver.DeleteAsync(emoji, ct);
        }

        public async Task<IReadOnlyList<CustomEmojiDto>> GetConversationEmojisAsync(Guid conversationId, IEnumerable<Guid> emojiIds, CancellationToken ct)
        {
            var ids = emojiIds.Distinct().ToList();
            if (ids.Count == 0)
            {
                return [];
            }

            var result = new List<CustomEmojiDto>();
            foreach (var emoji in await serverEmojiRepository.GetConversationEmojisAsync(conversationId, ids, ct))
            {
                await SetUrlAsync(emoji);
                result.Add(new CustomEmojiDto { Id = emoji.Id, Name = emoji.Name, Url = emoji.Url });
            }
            return result;
        }

        private async Task ValidateNameIsFreeAsync(Guid serverId, string name, Guid? excludeEmojiId, CancellationToken ct)
        {
            if (await serverEmojiRepository.ExistsServerEmojiWithNameAsync(serverId, name, excludeEmojiId, ct))
            {
                throw Invalid("Name", "There is an emoji with that name already");
            }
        }

        private async Task SetUrlAsync(ServerEmojiDto emoji)
        {
            emoji.Url = await mediaUrlService.GetViewUrlAsync(emoji.MediaFileId, emoji.ContentType, emoji.FileName) ?? "";
        }

        private static ValidationException Invalid(string property, string message)
            => new(new[] { new ValidationFailure(property, message) });
    }
}
