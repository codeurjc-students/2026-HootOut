using FluentValidation;
using FluentValidation.Results;
using HootOut.ChatChannels.Entities;
using HootOut.ChatChannels.Mappers;
using HootOut.ChatChannels.Repositories;
using HootOut.Contracts.ChatChannels.Dtos;
using HootOut.Contracts.ChatChannels.Requests;
using HootOut.Contracts.ChatChannels.Services;
using HootOut.Contracts.ChatServers.Services;
using HootOut.Contracts.Common.Saver;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Contracts.Permissions.Services;

namespace HootOut.ChatChannels.Services
{
    public class ChatChannelsService : IChatChannelsService
    {
        private readonly ISaver<ChatChannel> saver;
        private readonly IChatChannelRepository search;
        private readonly IPermissionsService permissionsService;
        private readonly IChatServerService chatServerService;

        public ChatChannelsService(ISaver<ChatChannel> saver,
            IChatChannelRepository chatChannelRepository,
            IPermissionsService permissionsService,
            IChatServerService chatServerService)
        {
            this.chatServerService = chatServerService ?? throw new ArgumentNullException(nameof(chatServerService));
            this.saver = saver ?? throw new ArgumentNullException(nameof(saver));
            this.search = chatChannelRepository ?? throw new ArgumentNullException(nameof(chatChannelRepository));
            this.permissionsService = permissionsService ?? throw new ArgumentNullException(nameof(permissionsService));
        }

        public async Task<ChatChannelDto> CreateChatChannelAsync(CreateChatChannelRequest request, Guid serverId, Guid userId, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (Guid.Empty == serverId)
            {
                throw new ValidationException(new[] { new ValidationFailure("Server", "The server is required") });
            }
            request.Validate();

            await permissionsService.ValidateUserHasPermissionAsync(serverId, userId, ServerPermissionType.CreateChannels, ct);

            ChatChannel newChannel = Persistable.CreateNew<ChatChannel>();
            newChannel.ChatServerId = serverId;
            newChannel.Name = request.Name;

            await saver.SaveAsync(newChannel, ct);

            return newChannel.ToDto();
        }

        public async Task<IEnumerable<ChatChannelDto>> GetChannelsByServerIdAsync(Guid serverId, Guid userId, CancellationToken ct = default)
        {
            // Only members of the server can see its channels
            await chatServerService.ValidateUserIsServerMemberAsync(serverId, userId, ct);

            return (await search.GetChannelsByServerId(serverId, ct)).Select(x => x.ToDto());
        }

        public async Task<ChatChannelDto> UpdateChatChannelAsync(UpdateChatChannelRequest request, Guid channelId, Guid userId, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (Guid.Empty == channelId)
            {
                throw new ValidationException(new[] { new ValidationFailure("Channel", "The channel is required") });
            }
            request.Validate();
            ChatChannel? channel = await search.GetChannelByIdAsync(channelId, ct);
            if (channel == null) throw new FluentValidation.ValidationException("Channel not found");

            await permissionsService.ValidateUserHasPermissionAsync(channel.ChatServerId, userId, ServerPermissionType.UpdateChannels, ct);

            channel.Name = request.Name;
            channel.ModifiedAt = DateTime.UtcNow;
            await saver.SaveAsync(channel, ct);

            return channel.ToDto();
        }

        public async Task<Guid> DeleteChatChannelAsync(Guid channelId, Guid userId, CancellationToken ct = default)
        {
            ChatChannel? channel = await search.GetChannelByIdAsync(channelId, ct);
            if (channel == null)
            {
                throw new ValidationException(new[] { new ValidationFailure("Channel", "Channel not found") });
            }

            await permissionsService.ValidateUserHasPermissionAsync(channel.ChatServerId, userId, ServerPermissionType.DeleteChannels, ct);

            await saver.DeleteAsync(channel, ct);

            return channel.Id;
        }
    }
}