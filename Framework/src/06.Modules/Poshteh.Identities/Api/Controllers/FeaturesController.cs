using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Poshteh.Endpoint.Api.Responses;
using Poshteh.Identities.Api.Authorization;
using Poshteh.Identities.Api.Requests;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Application.Features.Commands;
using Poshteh.Identities.Application.Features.Queries;
using Poshteh.Identities.Contracts.Permissions;

namespace Poshteh.Identities.Api.Controllers;

[Route("features")]
[Authorize(Policy = IdentitiesPolicies.Administration)]
internal sealed class FeaturesController : IdentitiesControllerBase
{
    [HttpGet]
    [RequireIdentityPermission(IdentityPermissions.PermissionsView)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<FeatureDto>>>(200)]
    public Task<IActionResult> GetList(CancellationToken cancellationToken) =>
        Query(new GetFeaturesQuery(), cancellationToken);

    [HttpGet("tree")]
    [RequireIdentityPermission(IdentityPermissions.PermissionsView)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<FeatureTreeNodeDto>>>(200)]
    public Task<IActionResult> GetTree(CancellationToken cancellationToken) =>
        Query(new GetFeatureTreeQuery(), cancellationToken);

    [HttpGet("{id:long}")]
    [RequireIdentityPermission(IdentityPermissions.PermissionsView)]
    [ProducesResponseType<ApiResponse<FeatureDto>>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> GetById(long id, CancellationToken cancellationToken) =>
        Query(new GetFeatureByIdQuery(id), cancellationToken);

    [HttpGet("{id:long}/accesses")]
    [RequireIdentityPermission(IdentityPermissions.PermissionsView)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<AccessDto>>>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> GetAccesses(long id, CancellationToken cancellationToken) =>
        Query(new GetFeatureAccessesQuery(id), cancellationToken);

    [HttpPost]
    [RequireIdentityPermission(IdentityPermissions.PermissionsCreate)]
    [ProducesResponseType<ApiResponse<FeatureDto>>(200)]
    [ProducesResponseType<ApiResponse<object>>(409)]
    public Task<IActionResult> Create([FromBody] CreateFeatureRequest request, CancellationToken cancellationToken) =>
        Command(new SaveFeatureCommand(ActorUserId, null, request.Key, request.Title, request.ParentId, request.IsEnabled,
            request.IsDependent, request.SortOrder), "Identities.Feature.Created", cancellationToken);

    [HttpPut("{id:long}")]
    [RequireIdentityPermission(IdentityPermissions.PermissionsUpdate)]
    [ProducesResponseType<ApiResponse<FeatureDto>>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> Update(long id, [FromBody] UpdateFeatureRequest request, CancellationToken cancellationToken) =>
        Command(new SaveFeatureCommand(ActorUserId, id, null, request.Title, request.ParentId, request.IsEnabled,
            request.IsDependent, request.SortOrder), "Identities.Feature.Updated", cancellationToken);

    [HttpPut("{id:long}/accesses")]
    [RequireIdentityPermission(IdentityPermissions.PermissionsUpdate)]
    [ProducesResponseType<ApiResponse>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> ReplaceAccesses(long id, [FromBody] ReplaceFeatureAccessesRequest request, CancellationToken cancellationToken) =>
        Command(new ReplaceFeatureAccessesCommand(ActorUserId, id, request.AccessIds ?? []), "Identities.Feature.AccessesReplaced", cancellationToken);

    [HttpDelete("{id:long}")]
    [RequireIdentityPermission(IdentityPermissions.PermissionsDelete)]
    [ProducesResponseType<ApiResponse>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    [ProducesResponseType<ApiResponse<object>>(409)]
    public Task<IActionResult> Delete(long id, CancellationToken cancellationToken) =>
        Command(new DeleteFeatureCommand(ActorUserId, id), "Identities.Feature.Deleted", cancellationToken);
}
