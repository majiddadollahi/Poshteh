namespace Poshteh.Identities.Application.Catalog;

/// <summary>
/// Declares the application's endpoints as accesses, after every <c>IIdentityPermissionCatalogContributor</c> ran:
/// an endpoint a contributor already declared is left as declared. Implemented by the API layer, which sees the routes.
/// </summary>
internal interface IEndpointCatalogSource
{
    void Contribute(PermissionCatalogBuilder builder);
}
