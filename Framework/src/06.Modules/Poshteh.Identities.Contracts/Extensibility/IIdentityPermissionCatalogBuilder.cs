namespace Poshteh.Identities.Contracts.Extensibility;

/// <summary>Collects the features and accesses a contributor declares. Keys are case-sensitive and unique.</summary>
public interface IIdentityPermissionCatalogBuilder
{
    /// <param name="parentKey">Key of the parent feature (for the feature tree), declared by any contributor.</param>
    IIdentityPermissionCatalogBuilder AddFeature(string key, string title, string? parentKey = null);

    /// <param name="featureKeys">Features that grant this access (required for <see cref="IdentityAccessMode.FeatureGated"/>).</param>
    IIdentityPermissionCatalogBuilder AddAccess(
        string key,
        string title,
        string httpMethod,
        string routePattern,
        IdentityAccessMode mode,
        params string[] featureKeys);
}
