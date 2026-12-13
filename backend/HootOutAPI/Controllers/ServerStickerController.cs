using HootOut.Contracts.ServerStickers.Dtos;
using HootOut.Contracts.ServerStickers.Requests;
using HootOut.Contracts.ServerStickers.Services;
using HootOut.HootOutAPI.Helpers;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace HootOut.HootOutAPI.Controllers
{
    [ApiController]
    [Route("api/v1/[controller]")]
    public class ServerStickerController : ControllerBase
    {
        private readonly ILogger<ServerStickerController> logger;
        private readonly IServerStickerService serverStickerService;

        public ServerStickerController(
            ILogger<ServerStickerController> logger,
            IServerStickerService serverStickerService)
        {
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
            this.serverStickerService = serverStickerService ?? throw new ArgumentNullException(nameof(serverStickerService));
        }

        /// <summary>
        /// Get every custom sticker of a server. Only for members of the server.
        /// </summary>
        /// <param name="serverId"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        [HttpGet("{serverId:guid}/stickers")]
        public async Task<ActionResult<IEnumerable<ServerStickerDto>>> GetServerStickersAsync([FromRoute] Guid serverId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await serverStickerService.GetServerStickersAsync(serverId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        /// <summary>
        /// Create a custom sticker in a server from an uploaded image
        /// </summary>
        /// <param name="request"></param>
        /// <param name="serverId"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        [HttpPost("{serverId:guid}/sticker")]
        public async Task<ActionResult<ServerStickerDto>> CreateServerStickerAsync([FromBody] CreateServerStickerRequest request, [FromRoute] Guid serverId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await serverStickerService.CreateServerStickerAsync(request, serverId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        /// <summary>
        /// Rename a custom sticker
        /// </summary>
        /// <param name="request"></param>
        /// <param name="serverId"></param>
        /// <param name="stickerId"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        [HttpPut("{serverId:guid}/sticker/{stickerId:guid}")]
        public async Task<ActionResult<ServerStickerDto>> UpdateServerStickerAsync([FromBody] UpdateServerStickerRequest request, [FromRoute] Guid serverId, [FromRoute] Guid stickerId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await serverStickerService.UpdateServerStickerAsync(request, serverId, stickerId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        /// <summary>
        /// Delete a custom sticker
        /// </summary>
        /// <param name="serverId"></param>
        /// <param name="stickerId"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        [HttpDelete("{serverId:guid}/sticker/{stickerId:guid}")]
        public async Task<ActionResult> DeleteServerStickerAsync([FromRoute] Guid serverId, [FromRoute] Guid stickerId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await serverStickerService.DeleteServerStickerAsync(serverId, stickerId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }
    }
}
