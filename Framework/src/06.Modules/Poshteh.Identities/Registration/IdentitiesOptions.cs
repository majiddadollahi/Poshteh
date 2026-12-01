using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

namespace Poshteh.Identities.Registration;

/// <summary>
/// Module settings. Values come from, in increasing priority: defaults, the <c>"Identities"</c> configuration
/// section (plus <c>ConnectionStrings:Identities</c>), and the <c>configure</c> delegate of
/// <see cref="IdentitiesServiceCollectionExtensions.AddPoshtehIdentities"/>. Validated at startup.
/// </summary>
public sealed class IdentitiesOptions
{
    public const string SectionName = "Identities";
    public const string ConnectionStringName = "Identities";

    /// <summary>Route prefix of every module endpoint, e.g. <c>identity</c> or <c>admin/identity</c>.</summary>
    public string RoutePrefix { get; set; } = "identity";

    /// <summary>
    /// Host authorization policy required by every management endpoint. When not set, the endpoints are
    /// closed (every request is denied) and a warning is logged at startup.
    /// </summary>
    public string? AdministrationPolicyName { get; set; }

    /// <summary>Host policy for the <c>me</c> endpoints; defaults to <see cref="AdministrationPolicyName"/>.</summary>
    public string? SelfServicePolicyName { get; set; }

    /// <summary>Claim that carries the numeric user id.</summary>
    public string UserIdClaimType { get; set; } = ClaimTypes.NameIdentifier;

    /// <summary>Members of this (active) role have every permission. Created as a system role by the initial setup.</summary>
    public string AdministratorRoleName { get; set; } = "admin";

    /// <summary>
    /// System role above the administrator role, created by the initial setup. Its (active) members have every
    /// permission, and only a developer can change the role, add or remove its members, or manage a user who has it.
    /// The last active developer cannot be removed. The user created by the initial setup is the first developer.
    /// </summary>
    public string DeveloperRoleName { get; set; } = "developer";

    /// <summary>
    /// System role created by the initial setup with no features; an administrator grants features to it. It cannot be
    /// renamed or deleted, but membership in it does not make a user administrator-only.
    /// </summary>
    public string PublicRoleName { get; set; } = "public";

    /// <summary>
    /// When <see langword="true"/> (default) each management endpoint also requires its <c>IdentityPermissions</c>
    /// key and the escalation rules apply. When <see langword="false"/> the host policy alone protects the API.
    /// </summary>
    public bool EnforcePermissions { get; set; } = true;

    /// <summary>SQL Server connection string; defaults to <c>ConnectionStrings:Identities</c>.</summary>
    public string? ConnectionString { get; set; }

    /// <summary>Extra DbContext configuration (e.g. retry policy, logging). Code only.</summary>
    public Action<DbContextOptionsBuilder>? ConfigureDbContext { get; set; }

    /// <summary>Applies pending migrations at startup. For development only; never enable it in production.</summary>
    public bool ApplyMigrationsOnStartup { get; set; }

    /// <summary>
    /// Key that <c>POST {RoutePrefix}/initial</c> requires. That endpoint seeds an empty database once: every endpoint
    /// (as an access) and feature, the system roles and the first user (administrator and developer). When not set, the
    /// endpoint is disabled. At least 16 characters; keep it in a secret store, not in appsettings.json.
    /// </summary>
    public string? SetupKey { get; set; }

    /// <summary>How often each instance checks whether permissions changed elsewhere.</summary>
    public TimeSpan AccessStampPollInterval { get; set; } = TimeSpan.FromSeconds(5);

    public int MaxPageSize { get; set; } = 100;

    /// <summary>
    /// Every user must have an email that no other user has (ASP.NET Core Identity <c>User.RequireUniqueEmail</c>).
    /// Off by default for compatibility. Turn it on when the host recovers accounts or signs in by email; note that
    /// it also makes the email required for every created or updated user.
    /// </summary>
    public bool RequireUniqueEmail { get; set; }

    public IdentitiesPasswordOptions Password { get; set; } = new();
}
