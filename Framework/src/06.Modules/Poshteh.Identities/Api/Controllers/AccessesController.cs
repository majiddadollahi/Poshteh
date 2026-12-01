using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Poshteh.Endpoint.Api.Responses;
using Poshteh.Identities.Api.Authorization;
using Poshteh.Identities.Api.Requests;
using Poshteh.Identities.Application.Accesses.Commands;
using Poshteh.Identities.Application.Accesses.Queries;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Contracts.Common;
using Poshteh.Identities.Contracts.Permissions;

namespace Poshteh.Identities.Api.Controllers;

[Route("accesses")]
[Authorize(Policy = IdentitiesPolicies.Administration)]
internal sealed class AccessesController : IdentitiesControllerBase
{
    [HttpGet]
    [RequireIdentityPermission(IdentityPermissions.PermissionsView)]
    [ProducesResponseType<ApiResponse<IdentityPage<AccessDto>>>(200)]
    public Task<IActionResult> GetList([FromQuery] AccessListRequest request, CancellationToken cancellationToken) =>
        Query(new GetAccessesQuery(request.Search, request.Source, request.Mode, request.Page, request.PageSize), cancellationToken);

    [HttpGet("tree")]
    [RequireIdentityPermission(IdentityPermissions.PermissionsView)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<AccessSourceNodeDto>>>(200)]
    public Task<IActionResult> GetTree(CancellationToken cancellationToken) =>
        Query(new GetAccessTreeQuery(), cancellationToken);

    [HttpGet("{id:long}")]
    [RequireIdentityPermission(IdentityPermissions.PermissionsView)]
    [ProducesResponseType<ApiResponse<AccessDto>>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> GetById(long id, CancellationToken cancellationToken) =>
        Query(new GetAccessByIdQuery(id), cancellationToken);

    [HttpPost]
    [RequireIdentityPermission(IdentityPermissions.PermissionsCreate)]
    [ProducesResponseType<ApiResponse<AccessDto>>(200)]
    [ProducesResponseType<ApiResponse<object>>(409)]
    public Task<IActionResult> Create([FromBody] CreateAccessRequest request, CancellationToken cancellationToken) =>
        Command(new SaveAccessCommand(ActorUserId, null, request.Key, request.Title, request.HttpMethod, request.RoutePattern,
            request.Mode, request.IsEnabled), "Identities.Access.Created", cancellationToken);

    [HttpPut("{id:long}")]
    [RequireIdentityPermission(IdentityPermissions.PermissionsUpdate)]
    [ProducesResponseType<ApiResponse<AccessDto>>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> Update(long id, [FromBody] UpdateAccessRequest request, CancellationToken cancellationToken) =>
        Command(new SaveAccessCommand(ActorUserId, id, null, request.Title, request.HttpMethod, request.RoutePattern,
            request.Mode, request.IsEnabled), "Identities.Access.Updated", cancellationToken);

    [HttpDelete("{id:long}")]
    [RequireIdentityPermission(IdentityPermissions.PermissionsDelete)]
    [ProducesResponseType<ApiResponse>(200)]
    [ProducesResponseType<ApiResponse<object>>(404)]
    public Task<IActionResult> Delete(long id, CancellationToken cancellationToken) =>
        Command(new DeleteAccessCommand(ActorUserId, id), "Identities.Access.Deleted", cancellationToken);
}
