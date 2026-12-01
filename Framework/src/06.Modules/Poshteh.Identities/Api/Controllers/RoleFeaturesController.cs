using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Poshteh.Endpoint.Api.Responses;
using Poshteh.Identities.Api.Authorization;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Application.RoleFeatures.Commands;
using Poshteh.Identities.Application.RoleFeatures.Queries;
using Poshteh.Identities.Contracts.Permissions;

namespace Poshteh.Identities.Api.Controllers;

[Route("role-feature/{roleId:long}")]
[Authorize(Policy = IdentitiesPolicies.Administration)]
internal sealed class RoleFeaturesController : IdentitiesControllerBase
{
    [HttpGet("features")]
    [RequireIdentityPermission(IdentityPermissions.RolesManageFeatures)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<FeatureDto>>>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> GetFeatures(long roleId, CancellationToken cancellationToken) =>
        Query(new GetRoleFeaturesQuery(roleId), cancellationToken);

    [HttpGet("all-features-with-selection")]
    [RequireIdentityPermission(IdentityPermissions.RolesManageFeatures)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<RoleFeatureSelectionDto>>>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> GetSelection(long roleId, CancellationToken cancellationToken) =>
        Query(new GetRoleFeatureSelectionQuery(roleId), cancellationToken);

    [HttpPost("features/{featureId:long}")]
    [RequireIdentityPermission(IdentityPermissions.RolesManageFeatures)]
    [ProducesResponseType<ApiResponse>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> Grant(long roleId, long featureId, CancellationToken cancellationToken) =>
        Command(new ChangeRoleFeatureCommand(ActorUserId, roleId, featureId, Assign: true, IncludeDescendants: false), "Identities.Role.FeatureGranted", cancellationToken);

    [HttpDelete("features/{featureId:long}")]
    [RequireIdentityPermission(IdentityPermissions.RolesManageFeatures)]
    [ProducesResponseType<ApiResponse>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> Revoke(long roleId, long featureId, CancellationToken cancellationToken) =>
        Command(new ChangeRoleFeatureCommand(ActorUserId, roleId, featureId, Assign: false, IncludeDescendants: false), "Identities.Role.FeatureRevoked", cancellationToken);

    [HttpPost("features/{featureId:long}/tree")]
    [RequireIdentityPermission(IdentityPermissions.RolesManageFeatures)]
    [ProducesResponseType<ApiResponse>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> GrantTree(long roleId, long featureId, CancellationToken cancellationToken) =>
        Command(new ChangeRoleFeatureCommand(ActorUserId, roleId, featureId, Assign: true, IncludeDescendants: true), "Identities.Role.FeatureGranted", cancellationToken);

    [HttpDelete("features/{featureId:long}/tree")]
    [RequireIdentityPermission(IdentityPermissions.RolesManageFeatures)]
    [ProducesResponseType<ApiResponse>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> RevokeTree(long roleId, long featureId, CancellationToken cancellationToken) =>
        Command(new ChangeRoleFeatureCommand(ActorUserId, roleId, featureId, Assign: false, IncludeDescendants: true), "Identities.Role.FeatureRevoked", cancellationToken);
}
