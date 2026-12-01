namespace Poshteh.Identities.Api.Authorization;

/// <summary>
/// The module's own policy names. Each one only delegates to the host policy configured in
/// <c>IdentitiesOptions</c>; when none is configured it denies every request (fail-closed).
/// </summary>
internal static class IdentitiesPolicies
{
    public const string Administration = "Poshteh.Identities.Administration";
    public const string SelfService = "Poshteh.Identities.SelfService";
}
