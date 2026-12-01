using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace Poshteh.Identities.Registration;

/// <summary>Startup validation (<c>ValidateOnStart</c>): a misconfiguration fails the host before it serves a request.</summary>
internal sealed partial class IdentitiesOptionsValidator : IValidateOptions<IdentitiesOptions>
{
    public ValidateOptionsResult Validate(string? name, IdentitiesOptions options)
    {
        var failures = new List<string>();

        if (!IsValidRoutePrefix(options.RoutePrefix))
        {
            failures.Add($"Identities:RoutePrefix '{options.RoutePrefix}' is invalid. Use one or more segments of letters, digits, '-' or '_', separated by '/', e.g. 'identity' or 'admin/identity'.");
        }

        // The connection string is checked when the host starts (IdentitiesStartupService), not here: design-time
        // tools (dotnet ef migrations script/bundle --connection ...) resolve the DbContext without one.

        if (string.IsNullOrWhiteSpace(options.AdministratorRoleName))
        {
            failures.Add("Identities:AdministratorRoleName must not be empty.");
        }

        if (string.IsNullOrWhiteSpace(options.DeveloperRoleName) || string.IsNullOrWhiteSpace(options.PublicRoleName))
        {
            failures.Add("Identities:DeveloperRoleName and PublicRoleName must not be empty.");
        }
        else if (new[] { options.AdministratorRoleName, options.DeveloperRoleName, options.PublicRoleName }
                     .Distinct(StringComparer.OrdinalIgnoreCase).Count() < 3)
        {
            failures.Add("Identities:AdministratorRoleName, DeveloperRoleName and PublicRoleName must all be different.");
        }

        if (string.IsNullOrWhiteSpace(options.UserIdClaimType))
        {
            failures.Add("Identities:UserIdClaimType must not be empty.");
        }

        if (options.MaxPageSize is < 1 or > 1000)
        {
            failures.Add("Identities:MaxPageSize must be between 1 and 1000.");
        }

        if (options.AccessStampPollInterval <= TimeSpan.Zero)
        {
            failures.Add("Identities:AccessStampPollInterval must be positive.");
        }

        if (options.Password.RequiredLength < 1 || options.Password.RequiredUniqueChars < 1)
        {
            failures.Add("Identities:Password:RequiredLength and RequiredUniqueChars must be at least 1.");
        }

        if (!string.IsNullOrEmpty(options.SetupKey) && options.SetupKey.Trim().Length < MinimumSetupKeyLength)
        {
            failures.Add($"Identities:SetupKey must be at least {MinimumSetupKeyLength} characters (or empty to disable the initial setup endpoint).");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    internal const int MinimumSetupKeyLength = 16;

    internal const string MissingConnectionMessage =
        "Identities: no SQL Server connection string. Set ConnectionStrings:Identities (or Identities:ConnectionString / options.ConnectionString).";

    internal static bool HasConnection(IdentitiesOptions options) =>
        !string.IsNullOrWhiteSpace(options.ConnectionString) || options.ConfigureDbContext is not null;

    internal static bool IsValidRoutePrefix(string? prefix) => prefix is not null && RoutePrefixPattern().IsMatch(prefix);

    [GeneratedRegex("^[A-Za-z0-9_-]+(/[A-Za-z0-9_-]+)*$")]
    private static partial Regex RoutePrefixPattern();
}
