using HootOut.Contracts.ChatServers.Dtos;
using HootOut.Contracts.ChatServers.Requests;
using HootOut.Contracts.ChatServers.Services;
using HootOut.Contracts.Common;
using HootOut.HootOutAPI.Helpers;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace HootOut.HootOutAPI.Controllers
{
    [ApiController]
    [Route("api/v1/[controller]")]
    public class ChatServersController : ControllerBase
    {
        private readonly ILogger<ChatServersController> logger;
        private readonly IChatServerService chatServerService;
        private readonly IServerMemberPresenceService memberPresenceService;

        public ChatServersController(
            ILogger<ChatServersController> logger,
            IChatServerService chatServerService,
            IServerMemberPresenceService memberPresenceService)
        {
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
            this.chatServerService = chatServerService ?? throw new ArgumentNullException(nameof(chatServerService));
            this.memberPresenceService = memberPresenceService ?? throw new ArgumentNullException(nameof(memberPresenceService));
        }

        [HttpGet("joined")]
        public async Task<ActionResult<PageResult<ChatServerDto>>> GetChatServersAsync(PageRequest request, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();
            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await chatServerService.GetServerDtosByUserIdAsync(request, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        [HttpPost]
        public async Task<ActionResult<ChatServerDto>> CreateChatServerAsync(CreateChatServerRequest request, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await chatServerService.CreateChatServerAsync(request, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        [HttpPut("{serverId:guid}")]
        public async Task<ActionResult<ChatServerDto>> UpdateChatServerAsync([FromBody] UpdateChatServerRequest request, [FromRoute] Guid serverId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await chatServerService.UpdateChatServerAsync(serverId, request, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        [HttpGet("{serverId:guid}/invitations")]
        public async Task<ActionResult<PageResult<ServerInvitationDto>>> GetServerInvitations([FromRoute] Guid serverId, PageRequest request, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await chatServerService.GetServerInvitationsAsync(serverId, Guid.Parse(userId), request, ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        [HttpGet("invitations")]
        public async Task<ActionResult<PageResult<ServerInvitationDto>>> GetUserServerInvitations([FromQuery] string? sortBy, [FromQuery] Guid? next, [FromQuery] bool descending, [FromQuery] int? pageSize, [FromQuery] string? search, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            var page = new PageRequest
            {
                Next = next,
                Descending = descending,
                PageSize = pageSize ?? 10,
                SortBy = sortBy,
                Search = search
            };

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await chatServerService.GetUserServerInvitations(Guid.Parse(userId), page, ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        [HttpPost("{serverId:guid}/invitations")]
        public async Task<ActionResult> InviteServerMember([FromBody] InviteServerMemberRequest request, [FromRoute] Guid serverId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await chatServerService.InviteMemberAsync(request, serverId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        [HttpPut("invitations/{invitationId:guid}")]
        public async Task<ActionResult> UpdateServerInvitation([FromBody] UpdateServerInvitationRequest request, [FromRoute] Guid invitationId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await chatServerService.UpdateServerInvitationAsync(request, invitationId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        [HttpGet("{serverId:guid}/members")]
        public async Task<ActionResult<PageResult<ServerMemberDto>>> GetServerMembers([FromRoute] Guid serverId, PageRequest request, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await chatServerService.GetServerMemberDtosAsync(serverId, Guid.Parse(userId), request, ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        /// <summary>Kicks the member <paramref name="memberId"/> (id of the ServerMember, not of the user) out of the server.</summary>
        [HttpDelete("{serverId:guid}/members/{memberId:guid}")]
        public async Task<ActionResult> KickServerMember([FromRoute] Guid serverId, [FromRoute] Guid memberId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await chatServerService.KickServerMemberAsync(serverId, memberId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        /// <summary>Online members, sorted by username. Not paginated: capped, with the real total.</summary>
        [HttpGet("{serverId:guid}/members/online")]
        public async Task<ActionResult<OnlineServerMembersDto>> GetOnlineServerMembers([FromRoute] Guid serverId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await memberPresenceService.GetOnlineMembersAsync(serverId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        /// <summary>Members that are not online, paginated. Sorted by username ascending by default.</summary>
        [HttpGet("{serverId:guid}/members/offline")]
        public async Task<ActionResult<PageResult<ServerMemberDto>>> GetOfflineServerMembers([FromRoute] Guid serverId, [FromQuery] string? sortBy, [FromQuery] Guid? next, [FromQuery] bool descending, [FromQuery] int? pageSize, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            var page = new PageRequest
            {
                Next = next,
                Descending = descending,
                PageSize = pageSize ?? 50,
                SortBy = sortBy
            };

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await memberPresenceService.GetOfflineMembersAsync(serverId, Guid.Parse(userId), page, ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        [HttpGet("{serverId:guid}")]
        public async Task<ActionResult<ChatServerDto>> GetChatServer([FromRoute] Guid serverId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await chatServerService.GetServerDtoByIdAsync(serverId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }
    }
}
