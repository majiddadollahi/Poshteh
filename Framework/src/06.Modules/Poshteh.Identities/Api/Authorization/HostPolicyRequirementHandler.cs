using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Poshteh.Identities.Api.Authorization;

/// <summary>
/// Succeeds only when the user is authenticated and satisfies the configured host policy. A missing policy
/// name or an unknown policy fails the requirement (never allows).
/// </summary>
internal sealed partial class HostPolicyRequirementHandler(
    IServiceProvider serviceProvider,
    IAuthorizationPolicyProvider policyProvider,
    ILogger<HostPolicyRequirementHandler> logger) : AuthorizationHandler<HostPolicyRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, HostPolicyRequirement requirement)
    {
        if (string.IsNullOrWhiteSpace(requirement.HostPolicyName) || context.User.Identity?.IsAuthenticated != true)
        {
            return;
        }

        if (await policyProvider.GetPolicyAsync(requirement.HostPolicyName) is null)
        {
            LogUnknownPolicy(logger, requirement.HostPolicyName);
            return;
        }

        // Resolved here, not in the constructor: IAuthorizationService depends on the registered handlers,
        // so constructor injection would be a circular dependency.
        var authorizationService = serviceProvider.GetRequiredService<IAuthorizationService>();
        var result = await authorizationService.AuthorizeAsync(context.User, context.Resource, requirement.HostPolicyName);
        if (result.Succeeded)
        {
            context.Succeed(requirement);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Identities: host authorization policy '{PolicyName}' is not registered; the request is denied.")]
    private static partial void LogUnknownPolicy(ILogger logger, string policyName);
}
