using HootOut.Contracts.ChatServers.Dtos;
using HootOut.Contracts.Common;
using HootOut.Contracts.Permissions.Dtos;
using HootOut.Contracts.Permissions.Enums;
using HootOut.Contracts.Permissions.Requests;
using HootOut.Contracts.Permissions.Services;
using HootOut.HootOutAPI.Helpers;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace HootOut.HootOutAPI.Controllers
{
    [ApiController]
    [Route("api/v1/[controller]")]
    public class ServerRoleController : ControllerBase
    {
        private readonly ILogger<ServerRoleController> logger;
        private readonly IPermissionsService permissionsService;

        public ServerRoleController(
            ILogger<ServerRoleController> logger,
            IPermissionsService permissionsService)
        {
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
            this.permissionsService = permissionsService ?? throw new ArgumentNullException(nameof(permissionsService));
        }

        /// <summary>
        /// Create a Server Role
        /// </summary>
        /// <param name="request"></param>
        /// <param name="serverId"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        [HttpPost("{serverId:guid}/role/")]
        public async Task<ActionResult<ServerRoleDto>> CreateServerRoleAsync([FromBody] CreateRoleRequest request, [FromRoute] Guid serverId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await permissionsService.CreateServerRoleAsync(request, serverId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        /// <summary>
        /// Update a Server Role
        /// </summary>
        /// <param name="request"></param>
        /// <param name="serverId"></param>
        /// <param name="roleId"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        [HttpPut("{serverId:guid}/role/{roleId:guid}")]
        public async Task<ActionResult<ServerRoleDto>> UpdateServerRoleAsync([FromBody] UpdateRoleRequest request, [FromRoute] Guid serverId, [FromRoute] Guid roleId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await permissionsService.UpdateServerRoleAsync(request, serverId, roleId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        /// <summary>
        /// Delete a Server Role
        /// </summary>
        /// <param name="serverId"></param>
        /// <param name="roleId"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        [HttpDelete("{serverId:guid}/role/{roleId:guid}")]
        public async Task<ActionResult> DeleteServerRoleAsync([FromRoute] Guid serverId, [FromRoute] Guid roleId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await permissionsService.DeleteServerRoleAsync(serverId, roleId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        /// <summary>
        /// Get a server role
        /// </summary>
        /// <param name="serverId"></param>
        /// <param name="roleId"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        [HttpGet("{serverId:guid}/role/{roleId:guid}")]
        public async Task<ActionResult<ServerRoleDto?>> GetServerRoleAsync([FromRoute] Guid serverId, [FromRoute] Guid roleId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await permissionsService.GetServerRoleAsync(serverId, roleId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        /// <summary>
        /// Get server roles
        /// </summary>
        /// <param name="page"></param>
        /// <param name="serverId"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        [HttpGet("{serverId:guid}/roles")]
        public async Task<ActionResult<PageResult<ServerRoleDto>>> GetServerRolesAsync(PageRequest page, [FromRoute] Guid serverId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await permissionsService.GetServerRolesAsync(page, serverId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        /// <summary>
        /// Add Member to role
        /// </summary>
        /// <param name="request"></param>
        /// <param name="serverId"></param>
        /// <param name="roleId"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        [HttpPost("{serverId:guid}/role/{roleId:guid}/member")]
        public async Task<ActionResult<MemberRoleDto>> AddMemberToRoleAsync([FromBody] AddMemberToRoleRequest request, [FromRoute] Guid serverId, [FromRoute] Guid roleId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await permissionsService.AddMemberToRoleAsync(request, serverId, roleId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        /// <summary>
        /// Get members in role
        /// </summary>
        /// <param name="request"></param>
        /// <param name="serverId"></param>
        /// <param name="roleId"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        [HttpGet("{serverId:guid}/role/{roleId:guid}/members")]
        public async Task<ActionResult<PageResult<MemberRoleDto>>> GetMembersInRoleAsync(PageRequest request, [FromRoute] Guid serverId, [FromRoute] Guid roleId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await permissionsService.GetMembersInRoleAsync(request, serverId, roleId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        [HttpGet("{serverId:guid}/role/{roleId:guid}/nonMembers")]
        public async Task<ActionResult<PageResult<ServerMemberDto>>> GetMembersNotInRoleAsync(PageRequest request, [FromRoute] Guid serverId, [FromRoute] Guid roleId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await permissionsService.GetMembersNotInRoleAsync(request, serverId, roleId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        /// <summary>
        /// Remove Member From Role 
        /// </summary>
        /// <param name="request"></param>
        /// <param name="serverId"></param>
        /// <param name="roleId"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        [HttpDelete("{serverId:guid}/role/{roleId:guid}/member/{memberId:guid}")]
        public async Task<ActionResult> RemoveMemberFromRoleAsync([FromRoute] Guid serverId, [FromRoute] Guid roleId, [FromRoute] Guid memberId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await permissionsService.RemoveMemberFromRoleAsync(serverId, roleId, memberId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        [HttpGet("{serverId:guid}/role/{roleId:guid}/permissions")]
        public async Task<ActionResult<IEnumerable<RolePermissionDto>>> GetRolePermissionsAsync([FromRoute] Guid serverId, [FromRoute] Guid roleId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await permissionsService.GetRolePermissionsAsync(serverId, roleId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }

        /// <summary>
        /// Update Role Permissions  
        /// </summary>
        /// <param name="request"></param>
        /// <param name="serverId"></param>
        /// <param name="roleId"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        [HttpPost("{serverId:guid}/role/{roleId:guid}/permissions")]
        public async Task<ActionResult<IEnumerable<RolePermissionDto>>> UpdateRolePermissionsAsync([FromBody] UpdateRolePermissionsRequest request, [FromRoute] Guid serverId, [FromRoute] Guid roleId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await permissionsService.UpdateRolePermissionsAsync(request, serverId, roleId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }
        /// <summary>
        /// Get User Permissions in a Server
        /// </summary>
        /// <param name="serverId"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        [HttpGet("{serverId:guid}/permissions")]
        public async Task<ActionResult<IEnumerable<ServerPermissionType>>> GetUserPermissionsAsync([FromRoute] Guid serverId, CancellationToken ct)
        {
            var userId = User.FindFirstValue("sub");
            if (userId is null)
                return Unauthorized();

            return await CommandLaunchHelper.LaunchAsync(
               logger,
               async () => await permissionsService.GetUserPermissionsInServerByIdAsync(serverId, Guid.Parse(userId), ct),
               BadRequest,
               (err) => StatusCode(StatusCodes.Status500InternalServerError, err)
           );
        }
    }
}
