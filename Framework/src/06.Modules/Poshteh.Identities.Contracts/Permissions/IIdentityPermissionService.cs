namespace Poshteh.Identities.Contracts.Permissions;

/// <summary>
/// Permission evaluation for the host's authorization. Inactive users have no permission; members of the
/// active administrator or developer role have every permission; everyone else has the keys of the enabled features of
/// their active roles. Results are cached and invalidated across instances (see the module documentation).
/// </summary>
public interface IIdentityPermissionService
{
    Task<bool> IsAdministratorAsync(long userId, CancellationToken cancellationToken = default);

    Task<bool> HasPermissionAsync(long userId, string permissionKey, CancellationToken cancellationToken = default);

    Task<bool> HasAnyPermissionAsync(long userId, IEnumerable<string> permissionKeys, CancellationToken cancellationToken = default);

    /// <summary>Feature keys granted to the user. For an administrator: every enabled feature key.</summary>
    Task<IReadOnlySet<string>> GetPermissionsAsync(long userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Evaluates a registered endpoint access (see <c>IIdentityPermissionCatalogContributor</c>) for a user:
    /// <c>Public</c> always allows, <c>Authenticated</c> allows any active user, <c>FeatureGated</c> needs one of the
    /// linked enabled features (or the administrator role). <paramref name="userId"/> is <see langword="null"/> for anonymous callers.
    /// </summary>
    /// <param name="routePattern">The route template as registered, e.g. <c>api/orders/{id}</c> (compared case-insensitively).</param>
    Task<IdentityEndpointAccessDecision> CheckEndpointAccessAsync(
        long? userId,
        string httpMethod,
        string routePattern,
        CancellationToken cancellationToken = default);

    /// <summary>A number that changes whenever any role, feature, access or membership changes; stable across instances.</summary>
    Task<long> GetAccessVersionAsync(CancellationToken cancellationToken = default);
}
