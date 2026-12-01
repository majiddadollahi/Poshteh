using Poshteh.Identities.Contracts.Extensibility;
using Poshteh.Identities.Infrastructure.Caching;

namespace Poshteh.Identities.Application.Catalog;

/// <summary>Collects declarations from every contributor and rejects duplicate keys across contributors.</summary>
internal sealed class PermissionCatalogBuilder : IIdentityPermissionCatalogBuilder
{
    private readonly Dictionary<string, FeatureDeclaration> _features = new(StringComparer.Ordinal);
    private readonly Dictionary<string, AccessDeclaration> _accesses = new(StringComparer.Ordinal);

    public string CurrentSource { get; set; } = string.Empty;

    public IReadOnlyCollection<FeatureDeclaration> Features => _features.Values;

    public IReadOnlyCollection<AccessDeclaration> Accesses => _accesses.Values;

    public bool HasFeature(string key) => _features.ContainsKey(key);

    public bool HasAccess(string key) => _accesses.ContainsKey(key);

    /// <summary>Whether an access is already declared for this endpoint (same method and route, as the registry matches them).</summary>
    public bool HasAccessFor(string httpMethod, string routePattern)
    {
        var identity = EndpointRegistry.IdentityOf(httpMethod, routePattern);
        return _accesses.Values.Any(access => EndpointRegistry.IdentityOf(access.HttpMethod, access.RoutePattern) == identity);
    }

    public IIdentityPermissionCatalogBuilder AddFeature(string key, string title, string? parentKey = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        if (!_features.TryAdd(key, new FeatureDeclaration(key, title, parentKey, CurrentSource)))
        {
            throw new InvalidOperationException($"Identities catalog: feature '{key}' is declared more than once ('{_features[key].Source}' and '{CurrentSource}').");
        }

        return this;
    }

    public IIdentityPermissionCatalogBuilder AddAccess(string key, string title, string httpMethod, string routePattern, IdentityAccessMode mode, params string[] featureKeys)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(httpMethod);
        ArgumentNullException.ThrowIfNull(routePattern);

        var declaration = new AccessDeclaration(
            key,
            title,
            httpMethod.Trim().ToUpperInvariant(),
            routePattern.Trim().Trim('/'),
            mode,
            featureKeys ?? [],
            CurrentSource);

        if (!_accesses.TryAdd(key, declaration))
        {
            throw new InvalidOperationException($"Identities catalog: access '{key}' is declared more than once ('{_accesses[key].Source}' and '{CurrentSource}').");
        }

        return this;
    }

    /// <summary>Unknown parent or feature references fail the initial setup with a clear message.</summary>
    public void Validate()
    {
        foreach (var feature in _features.Values.Where(feature => feature.ParentKey is not null && !_features.ContainsKey(feature.ParentKey)))
        {
            throw new InvalidOperationException($"Identities catalog: feature '{feature.Key}' references unknown parent '{feature.ParentKey}'.");
        }

        foreach (var access in _accesses.Values)
        {
            var unknown = access.FeatureKeys.FirstOrDefault(key => !_features.ContainsKey(key));
            if (unknown is not null)
            {
                throw new InvalidOperationException($"Identities catalog: access '{access.Key}' references unknown feature '{unknown}'.");
            }
        }
    }
}
