using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Poshteh.Endpoint.Api.Responses;
using Poshteh.Identities.Api.Authorization;
using Poshteh.Identities.Api.Requests;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Application.Users.Commands;
using Poshteh.Identities.Application.Users.Queries;
using Poshteh.Identities.Contracts.Common;
using Poshteh.Identities.Contracts.Permissions;

namespace Poshteh.Identities.Api.Controllers;

[Route("users")]
[Authorize(Policy = IdentitiesPolicies.Administration)]
internal sealed class UsersController : IdentitiesControllerBase
{
    [HttpGet]
    [RequireIdentityPermission(IdentityPermissions.UsersView, IdentityPermissions.UsersManageRoles)]
    [ProducesResponseType<ApiResponse<IdentityPage<UserListItemDto>>>(200)]
    public Task<IActionResult> GetList([FromQuery] UserListRequest request, CancellationToken cancellationToken) =>
        Query(new GetUsersQuery(request.Search, request.IsActive, request.RoleId, request.Page, request.PageSize), cancellationToken);

    /// <summary>Kept for route compatibility with the reference; same result as the list (organization columns are out of scope).</summary>
    [HttpGet("management")]
    [RequireIdentityPermission(IdentityPermissions.UsersView)]
    [ProducesResponseType<ApiResponse<IdentityPage<UserListItemDto>>>(200)]
    public Task<IActionResult> GetManagementList([FromQuery] UserListRequest request, CancellationToken cancellationToken) =>
        Query(new GetUsersQuery(request.Search, request.IsActive, request.RoleId, request.Page, request.PageSize), cancellationToken);

    [HttpGet("search")]
    [RequireIdentityPermission(IdentityPermissions.UsersView)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<UserSearchResultDto>>>(200)]
    public Task<IActionResult> Search([FromQuery] string? text, CancellationToken cancellationToken) =>
        Query(new SearchUsersQuery(text), cancellationToken);

    [HttpGet("{id:long}")]
    [RequireIdentityPermission(IdentityPermissions.UsersView, IdentityPermissions.UsersManageRoles)]
    [ProducesResponseType<ApiResponse<UserDto>>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> GetById(long id, CancellationToken cancellationToken) =>
        Query(new GetUserByIdQuery(id), cancellationToken);

    [HttpGet("{id:long}/roles")]
    [RequireIdentityPermission(IdentityPermissions.UsersManageRoles, IdentityPermissions.UsersView)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<RoleDto>>>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> GetRoles(long id, CancellationToken cancellationToken) =>
        Query(new GetUserRolesQuery(id), cancellationToken);

    [HttpPost("{id:long}/roles/{roleId:long}")]
    [RequireIdentityPermission(IdentityPermissions.UsersManageRoles)]
    [ProducesResponseType<ApiResponse>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> AssignRole(long id, long roleId, CancellationToken cancellationToken) =>
        Command(new ChangeUserRoleCommand(ActorUserId, id, roleId, Assign: true), "Identities.User.RoleAssigned", cancellationToken);

    [HttpDelete("{id:long}/roles/{roleId:long}")]
    [RequireIdentityPermission(IdentityPermissions.UsersManageRoles)]
    [ProducesResponseType<ApiResponse>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    [ProducesResponseType<ApiResponse<object>>(409)]
    public Task<IActionResult> RemoveRole(long id, long roleId, CancellationToken cancellationToken) =>
        Command(new ChangeUserRoleCommand(ActorUserId, id, roleId, Assign: false), "Identities.User.RoleRemoved", cancellationToken);

    [HttpPost]
    [RequireIdentityPermission(IdentityPermissions.UsersCreate)]
    [ProducesResponseType<ApiResponse<UserDto>>(200)]
    [ProducesResponseType<ApiResponse<object>>(409)]
    public Task<IActionResult> Create([FromBody] CreateUserRequest request, CancellationToken cancellationToken) =>
        Command(new CreateUserCommand(ActorUserId, request.UserName, request.Password, request.FirstName, request.LastName,
            request.Email, request.PhoneNumber, request.RoleIds), "Identities.User.Created", cancellationToken);

    [HttpPut("{id:long}")]
    [RequireIdentityPermission(IdentityPermissions.UsersUpdate)]
    [ProducesResponseType<ApiResponse<UserDto>>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> Update(long id, [FromBody] UpdateUserRequest request, CancellationToken cancellationToken) =>
        Command(new UpdateUserCommand(ActorUserId, id, request.FirstName, request.LastName, request.Email, request.PhoneNumber,
            request.ProfilePictureUrl), "Identities.User.Updated", cancellationToken);

    [HttpDelete("{id:long}")]
    [RequireIdentityPermission(IdentityPermissions.UsersDelete)]
    [ProducesResponseType<ApiResponse>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    [ProducesResponseType<ApiResponse<object>>(409)]
    public Task<IActionResult> Delete(long id, CancellationToken cancellationToken) =>
        Command(new DeleteUserCommand(ActorUserId, id), "Identities.User.Deleted", cancellationToken);

    [HttpPost("{id:long}/reset-password")]
    [RequireIdentityPermission(IdentityPermissions.UsersResetPassword)]
    [ProducesResponseType<ApiResponse>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> ResetPassword(long id, [FromBody] ResetPasswordRequest request, CancellationToken cancellationToken) =>
        Command(new ResetUserPasswordCommand(ActorUserId, id, request.NewPassword), "Identities.User.PasswordReset", cancellationToken);

    [HttpPost("{id:long}/activate")]
    [RequireIdentityPermission(IdentityPermissions.UsersActivate)]
    [ProducesResponseType<ApiResponse>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> Activate(long id, CancellationToken cancellationToken) =>
        Command(new SetUserActiveCommand(ActorUserId, id, IsActive: true), "Identities.User.Activated", cancellationToken);

    [HttpPost("{id:long}/deactivate")]
    [RequireIdentityPermission(IdentityPermissions.UsersDeactivate)]
    [ProducesResponseType<ApiResponse>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    [ProducesResponseType<ApiResponse<object>>(409)]
    public Task<IActionResult> Deactivate(long id, CancellationToken cancellationToken) =>
        Command(new SetUserActiveCommand(ActorUserId, id, IsActive: false), "Identities.User.Deactivated", cancellationToken);
}
