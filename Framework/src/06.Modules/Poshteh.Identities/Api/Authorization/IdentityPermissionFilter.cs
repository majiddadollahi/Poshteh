using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using Poshteh.Core.Contract.Localization;
using Poshteh.Endpoint.Api.Responses;
using Poshteh.Identities.Contracts.Permissions;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Registration;

namespace Poshteh.Identities.Api.Authorization;

/// <summary>
/// Runs after the host policy passed: requires a numeric user id claim (401 otherwise) and, when permissions are
/// enforced, one of the action's permission keys (403 otherwise). Responses use the <see cref="ApiResponse"/> shape.
/// </summary>
internal sealed class IdentityPermissionFilter(
    string[] permissionKeys,
    IIdentityPermissionService permissions,
    IJsonMessageLocalizer localizer,
    IOptions<IdentitiesOptions> options) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var userId = IdentitiesClaims.GetUserId(context.HttpContext.User, options.Value.UserIdClaimType);
        if (userId is null)
        {
            context.Result = Deny(IdentitiesErrors.Unauthorized.Code, StatusCodes.Status401Unauthorized);
            return;
        }

        // No keys (the "me" endpoints): only the user id is required.
        if (options.Value.EnforcePermissions && permissionKeys.Length > 0 &&
            !await permissions.HasAnyPermissionAsync(userId.Value, permissionKeys, context.HttpContext.RequestAborted))
        {
            context.Result = Deny(IdentitiesErrors.Forbidden.Code, StatusCodes.Status403Forbidden);
            return;
        }

        await next();
    }

    private ObjectResult Deny(string code, int statusCode)
    {
        var message = localizer.Get(code);
        return new ObjectResult(ApiResponse<object>.Fail(message, code, [new ApiError { Code = code, Message = message }]))
        {
            StatusCode = statusCode
        };
    }
}
