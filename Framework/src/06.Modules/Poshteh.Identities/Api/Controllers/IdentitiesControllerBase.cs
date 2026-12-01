using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Poshteh.Core.ApplicationService;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Endpoint.Api.Controllers;
using Poshteh.Endpoint.Api.Responses;
using Poshteh.Identities.Api.Authorization;
using Poshteh.Identities.Registration;

namespace Poshteh.Identities.Api.Controllers;

/// <summary>
/// Base of every module controller: <c>ApiResponse</c> envelope (T10), relative routes (the prefix comes from
/// <c>IdentitiesApiConvention</c>) and dispatch through the stack's CQRS pipeline. Controllers stay thin.
/// </summary>
[Produces("application/json")]
[ProducesResponseType<ApiResponse<object>>(400)]
[ProducesResponseType<ApiResponse<object>>(401)]
[ProducesResponseType<ApiResponse<object>>(403)]
internal abstract class IdentitiesControllerBase : BaseApiController
{
    /// <summary>The authenticated caller; guaranteed by <see cref="IdentityPermissionFilter"/> on every action.</summary>
    protected long ActorUserId =>
        IdentitiesClaims.GetUserId(User, HttpContext.RequestServices.GetRequiredService<IOptions<IdentitiesOptions>>().Value.UserIdClaimType)
        ?? throw new InvalidOperationException("Identities: the action ran without an authenticated user id.");

    protected async Task<IActionResult> Query<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken) =>
        HandleResult(await HttpContext.RequestServices.GetRequiredService<IQueryDispatcher>().Send(query, cancellationToken));

    protected async Task<IActionResult> Command<TResponse>(ICommand<TResponse> command, string successMessageCode, CancellationToken cancellationToken) =>
        HandleResult(await HttpContext.RequestServices.GetRequiredService<ICommandDispatcher>().Send(command, cancellationToken), successMessageCode);

    /// <summary>For commands without a payload: success is <c>{ success: true, message, code }</c> with no data.</summary>
    protected async Task<IActionResult> Command(ICommand<Unit> command, string successMessageCode, CancellationToken cancellationToken)
    {
        var result = await HttpContext.RequestServices.GetRequiredService<ICommandDispatcher>().Send(command, cancellationToken);
        return result.IsSuccess ? OkResponse(successMessageCode) : FailFromError(result.Error);
    }
}
