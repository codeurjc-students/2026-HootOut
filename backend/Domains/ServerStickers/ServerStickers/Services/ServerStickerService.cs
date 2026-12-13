using FluentValidation;
using FluentValidation.Results;
using HootOut.CommonDomain.FileStorage;
using HootOut.Contracts.ChatServers.Services;
using HootOut.Contracts.Common.Saver;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Contracts.Permissions.Services;
using HootOut.Contracts.ServerStickers;
using HootOut.Contracts.ServerStickers.Dtos;
using HootOut.Contracts.ServerStickers.Requests;
using HootOut.Contracts.ServerStickers.Services;
using HootOut.ServerStickers.Entities;
using HootOut.ServerStickers.Mappers;
using HootOut.ServerStickers.Repositories;

namespace HootOut.ServerStickers.Services
{
    public class ServerStickerService : IServerStickerService
    {
        private readonly ISaver<ServerSticker> serverStickerSaver;
        private readonly IServerStickerRepository serverStickerRepository;
        private readonly IPermissionsService permissionsService;
        private readonly IChatServerService chatServerService;
        private readonly IMediaUrlService mediaUrlService;

        public ServerStickerService(
            ISaver<ServerSticker> serverStickerSaver,
            IServerStickerRepository serverStickerRepository,
            IPermissionsService permissionsService,
            IChatServerService chatServerService,
            IMediaUrlService mediaUrlService)
        {
            this.serverStickerSaver = serverStickerSaver ?? throw new ArgumentNullException(nameof(serverStickerSaver));
            this.serverStickerRepository = serverStickerRepository ?? throw new ArgumentNullException(nameof(serverStickerRepository));
            this.permissionsService = permissionsService ?? throw new ArgumentNullException(nameof(permissionsService));
            this.chatServerService = chatServerService ?? throw new ArgumentNullException(nameof(chatServerService));
            this.mediaUrlService = mediaUrlService ?? throw new ArgumentNullException(nameof(mediaUrlService));
        }

        public async Task<IEnumerable<ServerStickerDto>> GetServerStickersAsync(Guid serverId, Guid userId, CancellationToken ct)
        {
            await chatServerService.ValidateUserIsServerMemberAsync(serverId, userId, ct);

            var stickers = (await serverStickerRepository.GetServerStickersAsync(serverId, ct)).ToList();
            foreach (var sticker in stickers)
            {
                await SetUrlAsync(sticker);
            }

            return stickers;
        }

        public async Task<ServerStickerDto> CreateServerStickerAsync(CreateServerStickerRequest request, Guid serverId, Guid userId, CancellationToken ct)
        {
            ArgumentNullException.ThrowIfNull(request);
            request.Validate();

            await permissionsService.ValidateUserHasPermissionAsync(serverId, userId, ServerPermissionType.ManageStickers, ct);

            // Several stickers can have the same name: it is not written in the text
            var name = request.Name.Trim();

            var count = await serverStickerRepository.CountServerStickersAsync(serverId, ct);
            if (count >= ServerStickerLimits.MaxStickersPerServer)
            {
                throw Invalid("Stickers", $"The server already has {ServerStickerLimits.MaxStickersPerServer} stickers");
            }

            var mediaFile = await serverStickerRepository.GetMediaFileAsync(request.MediaFileId, ct);
            if (mediaFile == null || mediaFile.OwnerId != userId)
            {
                throw Invalid("MediaFileId", "The image cannot be found");
            }
            if (!ServerStickerLimits.AllowedContentTypes.Contains(mediaFile.ContentType))
            {
                throw Invalid("MediaFileId", "The image must be a PNG, GIF, WEBP or JPEG");
            }
            if (mediaFile.BytesSize > ServerStickerLimits.MaxStickerBytes)
            {
                throw Invalid("MediaFileId", $"The image cannot be larger than {ServerStickerLimits.MaxStickerBytes / 1024} KB");
            }

            var sticker = Persistable.CreateNew<ServerSticker>();
            sticker.Name = name;
            sticker.ChatServerId = serverId;
            sticker.MediaFileId = mediaFile.Id;
            sticker.CreatorId = userId;

            await serverStickerSaver.SaveAsync(sticker, ct);

            var dto = sticker.ToDto(mediaFile);
            await SetUrlAsync(dto);
            return dto;
        }

        public async Task<ServerStickerDto> UpdateServerStickerAsync(UpdateServerStickerRequest request, Guid serverId, Guid stickerId, Guid userId, CancellationToken ct)
        {
            ArgumentNullException.ThrowIfNull(request);
            request.Validate();

            await permissionsService.ValidateUserHasPermissionAsync(serverId, userId, ServerPermissionType.ManageStickers, ct);

            var sticker = await serverStickerRepository.GetServerStickerByIdAsync(serverId, stickerId, ct)
                ?? throw Invalid("Sticker", "The sticker cannot be found");

            var name = request.Name.Trim();

            sticker.Name = name;
            sticker.ModifiedAt = DateTime.UtcNow;
            await serverStickerSaver.SaveAsync(sticker, ct);

            var dto = await serverStickerRepository.GetServerStickerDtoByIdAsync(serverId, stickerId, ct)
                ?? throw Invalid("Sticker", "The sticker cannot be found");
            await SetUrlAsync(dto);
            return dto;
        }

        public async Task DeleteServerStickerAsync(Guid serverId, Guid stickerId, Guid userId, CancellationToken ct)
        {
            await permissionsService.ValidateUserHasPermissionAsync(serverId, userId, ServerPermissionType.ManageStickers, ct);

            var sticker = await serverStickerRepository.GetServerStickerByIdAsync(serverId, stickerId, ct)
                ?? throw Invalid("Sticker", "The sticker cannot be found");

            await serverStickerSaver.DeleteAsync(sticker, ct);
        }

        public async Task<IReadOnlyList<MessageStickerDto>> GetConversationStickersAsync(Guid conversationId, IEnumerable<Guid> stickerIds, CancellationToken ct)
        {
            var ids = stickerIds.Distinct().ToList();
            if (ids.Count == 0)
            {
                return [];
            }

            var result = new List<MessageStickerDto>();
            foreach (var sticker in await serverStickerRepository.GetConversationStickersAsync(conversationId, ids, ct))
            {
                await SetUrlAsync(sticker);
                result.Add(new MessageStickerDto { Id = sticker.Id, Name = sticker.Name, Url = sticker.Url });
            }
            return result;
        }

        public async Task<IReadOnlyDictionary<Guid, MessageStickerDto>> GetMessagesStickersAsync(Guid conversationId, IEnumerable<Guid> messageIds, CancellationToken ct)
        {
            var ids = messageIds.Distinct().ToList();
            var result = new Dictionary<Guid, MessageStickerDto>();
            if (ids.Count == 0)
            {
                return result;
            }

            foreach (var (messageId, sticker) in await serverStickerRepository.GetMessagesStickersAsync(conversationId, ids, ct))
            {
                await SetUrlAsync(sticker);
                result[messageId] = new MessageStickerDto { Id = sticker.Id, Name = sticker.Name, Url = sticker.Url };
            }
            return result;
        }

        private async Task SetUrlAsync(ServerStickerDto sticker)
        {
            sticker.Url = await mediaUrlService.GetViewUrlAsync(sticker.MediaFileId, sticker.ContentType, sticker.FileName) ?? "";
        }

        private static ValidationException Invalid(string property, string message)
            => new(new[] { new ValidationFailure(property, message) });
    }
}
