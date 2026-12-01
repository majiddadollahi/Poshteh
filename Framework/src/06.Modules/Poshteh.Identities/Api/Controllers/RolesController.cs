using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Poshteh.Endpoint.Api.Responses;
using Poshteh.Identities.Api.Authorization;
using Poshteh.Identities.Api.Requests;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Application.Roles.Commands;
using Poshteh.Identities.Application.Roles.Queries;
using Poshteh.Identities.Application.Users.Commands;
using Poshteh.Identities.Application.Users.Queries;
using Poshteh.Identities.Contracts.Permissions;

namespace Poshteh.Identities.Api.Controllers;

[Route("roles")]
[Authorize(Policy = IdentitiesPolicies.Administration)]
internal sealed class RolesController : IdentitiesControllerBase
{
    [HttpGet]
    [RequireIdentityPermission(IdentityPermissions.RolesView, IdentityPermissions.UsersManageRoles)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<RoleDto>>>(200)]
    public Task<IActionResult> GetList([FromQuery] RoleListRequest request, CancellationToken cancellationToken) =>
        Query(new GetRolesQuery(request.Search, request.IsActive), cancellationToken);

    [HttpGet("{id:long}")]
    [RequireIdentityPermission(IdentityPermissions.RolesView, IdentityPermissions.UsersManageRoles, IdentityPermissions.RolesManageFeatures)]
    [ProducesResponseType<ApiResponse<RoleDto>>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> GetById(long id, CancellationToken cancellationToken) =>
        Query(new GetRoleByIdQuery(id), cancellationToken);

    [HttpPost]
    [RequireIdentityPermission(IdentityPermissions.RolesCreate)]
    [ProducesResponseType<ApiResponse<RoleDto>>(200)]
    [ProducesResponseType<ApiResponse<object>>(409)]
    public Task<IActionResult> Create([FromBody] SaveRoleRequest request, CancellationToken cancellationToken) =>
        Command(new SaveRoleCommand(ActorUserId, null, request.Name, request.Description), "Identities.Role.Created", cancellationToken);

    [HttpPut("{id:long}")]
    [RequireIdentityPermission(IdentityPermissions.RolesUpdate)]
    [ProducesResponseType<ApiResponse<RoleDto>>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    [ProducesResponseType<ApiResponse<object>>(409)]
    public Task<IActionResult> Update(long id, [FromBody] SaveRoleRequest request, CancellationToken cancellationToken) =>
        Command(new SaveRoleCommand(ActorUserId, id, request.Name, request.Description), "Identities.Role.Updated", cancellationToken);

    [HttpDelete("{id:long}")]
    [RequireIdentityPermission(IdentityPermissions.RolesDelete)]
    [ProducesResponseType<ApiResponse>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    [ProducesResponseType<ApiResponse<object>>(409)]
    public Task<IActionResult> Delete(long id, CancellationToken cancellationToken) =>
        Command(new DeleteRoleCommand(ActorUserId, id), "Identities.Role.Deleted", cancellationToken);

    [HttpPost("{id:long}/activate")]
    [RequireIdentityPermission(IdentityPermissions.RolesActivate)]
    [ProducesResponseType<ApiResponse>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> Activate(long id, CancellationToken cancellationToken) =>
        Command(new SetRoleActiveCommand(ActorUserId, id, IsActive: true), "Identities.Role.Activated", cancellationToken);

    [HttpPost("{id:long}/deactivate")]
    [RequireIdentityPermission(IdentityPermissions.RolesDeactivate)]
    [ProducesResponseType<ApiResponse>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    [ProducesResponseType<ApiResponse<object>>(409)]
    public Task<IActionResult> Deactivate(long id, CancellationToken cancellationToken) =>
        Command(new SetRoleActiveCommand(ActorUserId, id, IsActive: false), "Identities.Role.Deactivated", cancellationToken);

    [HttpPost("{roleId:long}/users/{userId:long}")]
    [RequireIdentityPermission(IdentityPermissions.UsersManageRoles)]
    [ProducesResponseType<ApiResponse>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> AddUser(long roleId, long userId, CancellationToken cancellationToken) =>
        Command(new ChangeUserRoleCommand(ActorUserId, userId, roleId, Assign: true), "Identities.User.RoleAssigned", cancellationToken);

    [HttpDelete("{roleId:long}/users/{userId:long}")]
    [RequireIdentityPermission(IdentityPermissions.UsersManageRoles)]
    [ProducesResponseType<ApiResponse>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    [ProducesResponseType<ApiResponse<object>>(409)]
    public Task<IActionResult> RemoveUser(long roleId, long userId, CancellationToken cancellationToken) =>
        Command(new ChangeUserRoleCommand(ActorUserId, userId, roleId, Assign: false), "Identities.User.RoleRemoved", cancellationToken);

    [HttpGet("users/{userId:long}")]
    [RequireIdentityPermission(IdentityPermissions.UsersManageRoles, IdentityPermissions.RolesView)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<RoleDto>>>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> GetRolesOfUser(long userId, CancellationToken cancellationToken) =>
        Query(new GetUserRolesQuery(userId), cancellationToken);

    [HttpGet("{roleId:long}/users")]
    [RequireIdentityPermission(IdentityPermissions.UsersManageRoles, IdentityPermissions.RolesView)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<RoleUserDto>>>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> GetUsersOfRole(long roleId, CancellationToken cancellationToken) =>
        Query(new GetRoleUsersQuery(roleId), cancellationToken);
}
