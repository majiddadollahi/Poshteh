namespace Poshteh.Identities.Infrastructure.Caching;

/// <summary>
/// What one user can do, as of one access-stamp generation. <see cref="IsAdministrator"/> means full access and is
/// true for members of the administrator or the developer role; <see cref="IsDeveloper"/> marks the developer role only.
/// </summary>
internal sealed record PermissionSnapshot(bool IsActive, bool IsAdministrator, bool IsDeveloper, IReadOnlySet<string> FeatureKeys)
{
    public static PermissionSnapshot None { get; } = new(false, false, false, new HashSet<string>(StringComparer.Ordinal));
}
