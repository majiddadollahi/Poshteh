using Poshteh.Identities.Contracts.Extensibility;

namespace Poshteh.Identities.Infrastructure.Caching;

/// <summary>Enabled accesses keyed by <c>METHOD route</c>, with the enabled feature keys that grant each one.</summary>
internal sealed class EndpointRegistry(IReadOnlyDictionary<string, EndpointRegistry.Entry> entries)
{
    public sealed record Entry(IdentityAccessMode Mode, IReadOnlySet<string> FeatureKeys);

    public static string IdentityOf(string httpMethod, string routePattern) =>
        httpMethod.Trim().ToUpperInvariant() + " " + NormalizeRoute(routePattern);

    public static string NormalizeRoute(string routePattern) =>
        routePattern.Trim().Trim('/').ToLowerInvariant();

    public bool TryGet(string httpMethod, string routePattern, out Entry entry) =>
        entries.TryGetValue(IdentityOf(httpMethod, routePattern), out entry!);
}
