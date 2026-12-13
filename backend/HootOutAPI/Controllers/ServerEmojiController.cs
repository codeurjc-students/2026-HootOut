using HootOut.Contracts.ServerEmojis.Dtos;
using HootOut.Contracts.ServerEmojis.Requests;
using HootOut.Contracts.ServerEmojis.Services;
using HootOut.HootOutAPI.Helpers;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace HootOut.HootOutAPI.Controllers
{
    [ApiController]
    [Route("api/v1/[controller]")]
    public class ServerEmojiController : ControllerBase
    {
        private readonly ILogger<ServerEmojiController> logger;
        private readonly IServerEmojiService serverEmojiService;

        public ServerEmojiController(
            ILogger<ServerEmojiController> logger,
            IServerEmojiService serverEmojiService)
        {
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
            this.serverEmojiService = serverEmojiService ?? throw new ArgumentNullException(nameof(serverEmojiService));
        }

        /// <summary>
        /// Get every custom emoji of a server. Only for members of the server.
        /// </summary>
        /// <param name="serverId"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        [HttpGet("{serverId:guid}/emojis")]
        public async Task<ActionResult<IEnumerable<ServerEmojiDto>>> GetServerEmojisAsync([FromRoute] Guid serverId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await serverEmojiService.GetServerEmojisAsync(serverId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        /// <summary>
        /// Create a custom emoji in a server from an uploaded image
        /// </summary>
        /// <param name="request"></param>
        /// <param name="serverId"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        [HttpPost("{serverId:guid}/emoji")]
        public async Task<ActionResult<ServerEmojiDto>> CreateServerEmojiAsync([FromBody] CreateServerEmojiRequest request, [FromRoute] Guid serverId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await serverEmojiService.CreateServerEmojiAsync(request, serverId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        /// <summary>
        /// Rename a custom emoji
        /// </summary>
        /// <param name="request"></param>
        /// <param name="serverId"></param>
        /// <param name="emojiId"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        [HttpPut("{serverId:guid}/emoji/{emojiId:guid}")]
        public async Task<ActionResult<ServerEmojiDto>> UpdateServerEmojiAsync([FromBody] UpdateServerEmojiRequest request, [FromRoute] Guid serverId, [FromRoute] Guid emojiId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await serverEmojiService.UpdateServerEmojiAsync(request, serverId, emojiId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        /// <summary>
        /// Delete a custom emoji
        /// </summary>
        /// <param name="serverId"></param>
        /// <param name="emojiId"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        [HttpDelete("{serverId:guid}/emoji/{emojiId:guid}")]
        public async Task<ActionResult> DeleteServerEmojiAsync([FromRoute] Guid serverId, [FromRoute] Guid emojiId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await serverEmojiService.DeleteServerEmojiAsync(serverId, emojiId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }
    }
}
