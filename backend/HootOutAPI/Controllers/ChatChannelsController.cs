using HootOut.Contracts.ChatChannels.Dtos;
using HootOut.Contracts.ChatChannels.Requests;
using HootOut.Contracts.ChatChannels.Services;
using HootOut.HootOutAPI.Helpers;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace HootOut.HootOutAPI.Controllers
{
    [ApiController]
    [Route("api/v1")]
    public class ChatChannelsController : ControllerBase
    {
        private ILogger<ChatChannelsController> logger;

        private IChatChannelsService chatChannelsService;

        public ChatChannelsController(
            ILogger<ChatChannelsController> logger,
            IChatChannelsService chatChannelsService)
        {
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
            this.chatChannelsService = chatChannelsService ?? throw new ArgumentNullException(nameof(chatChannelsService));
        }

        [HttpGet("ChatServers/{serverId:guid}/channels")]
        public async Task<ActionResult<IEnumerable<ChatChannelDto>>> GetChannelsByServerId([FromRoute] Guid serverId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await chatChannelsService.GetChannelsByServerIdAsync(serverId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        [HttpPost("ChatServers/{serverId:guid}/channels")]
        public async Task<ActionResult<ChatChannelDto>> CreateChatChannel([FromBody] CreateChatChannelRequest request, [FromRoute] Guid serverId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await chatChannelsService.CreateChatChannelAsync(request, serverId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        [HttpPut("ChatChannels/{channelId:guid}")]
        public async Task<ActionResult<ChatChannelDto>> UpdateChatChannel([FromBody] UpdateChatChannelRequest request, [FromRoute] Guid channelId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();
            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await chatChannelsService.UpdateChatChannelAsync(request, channelId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        [HttpDelete("ChatChannels/{channelId:guid}")]
        public async Task<ActionResult<Guid>> DeleteChatChannel([FromRoute] Guid channelId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();
            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await chatChannelsService.DeleteChatChannelAsync(channelId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }
    }
}
