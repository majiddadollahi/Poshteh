using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Registration;

/// <summary>
/// Runs before the server starts listening: reports the fail-closed state of the management API and whether the
/// initial setup endpoint is enabled, and — only when explicitly enabled — applies migrations (development).
/// </summary>
internal sealed partial class IdentitiesStartupService(
    IServiceScopeFactory scopeFactory,
    IOptions<IdentitiesOptions> options,
    ILogger<IdentitiesStartupService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!IdentitiesOptionsValidator.HasConnection(options.Value))
        {
            throw new InvalidOperationException(IdentitiesOptionsValidator.MissingConnectionMessage);
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var settings = options.Value;

        await ReportAuthorizationAsync(services, settings);

        if (settings.ApplyMigrationsOnStartup)
        {
            LogApplyingMigrations(logger);
            await services.GetRequiredService<IdentitiesDbContext>().Database.MigrateAsync(cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(settings.SetupKey))
        {
            LogSetupEnabled(logger, settings.RoutePrefix);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task ReportAuthorizationAsync(IServiceProvider services, IdentitiesOptions settings)
    {
        if (string.IsNullOrWhiteSpace(settings.AdministrationPolicyName))
        {
            LogPolicyNotConfigured(logger);
        }
        else if (await services.GetRequiredService<IAuthorizationPolicyProvider>().GetPolicyAsync(settings.AdministrationPolicyName) is null)
        {
            LogPolicyMissing(logger, settings.AdministrationPolicyName);
        }

        var schemes = services.GetService<IAuthenticationSchemeProvider>();
        if (schemes is null || !(await schemes.GetAllSchemesAsync()).Any())
        {
            LogNoAuthentication(logger);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Identities: no AdministrationPolicyName is configured, so every management API request is denied. Set Identities:AdministrationPolicyName to a host authorization policy.")]
    private static partial void LogPolicyNotConfigured(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Identities: the administration policy '{PolicyName}' is not registered with AddAuthorization; every management API request is denied.")]
    private static partial void LogPolicyMissing(ILogger logger, string policyName);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Identities: the host has no authentication scheme, so the management APIs cannot authenticate anyone and stay closed.")]
    private static partial void LogNoAuthentication(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Identities: applying database migrations at startup (ApplyMigrationsOnStartup). Do not enable this in production.")]
    private static partial void LogApplyingMigrations(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Identities: the initial setup endpoint POST /{RoutePrefix}/initial is enabled (Identities:SetupKey). It works only on an empty database; remove the key once the setup is done.")]
    private static partial void LogSetupEnabled(ILogger logger, string routePrefix);
}
