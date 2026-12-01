namespace Poshteh.Identities.Contracts.Extensibility;

/// <summary>
/// Lets the host (and other modules) declare their own features and endpoint accesses. Register any number
/// of implementations in DI; the initial setup (<c>POST {prefix}/initial</c>) writes them into the empty database,
/// together with every endpoint it discovers. An access declared here wins over the discovered one for the same
/// method and route. Features and accesses added later are managed through the management API.
/// </summary>
public interface IIdentityPermissionCatalogContributor
{
    /// <summary>Name shown in the access catalog (e.g. the application or module name).</summary>
    string Source { get; }

    void Contribute(IIdentityPermissionCatalogBuilder builder);
}
