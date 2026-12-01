using Poshteh.Identities.Contracts.Extensibility;
using Poshteh.Identities.Contracts.Permissions;
using Poshteh.Identities.Contracts.Users;

namespace Poshteh.Identities.ContractTests;

/// <summary>A sample consumer module that only knows the Identities contracts.</summary>
public sealed class SampleOrdersModule(IIdentityUserReader users, IIdentityPermissionService permissions) : IIdentityPermissionCatalogContributor
{
    public const string ViewOrders = "Orders.View";

    public string Source => "Orders";

    public void Contribute(IIdentityPermissionCatalogBuilder builder) =>
        builder
            .AddFeature(ViewOrders, "View orders")
            .AddAccess("Orders.List", "List orders", "GET", "api/orders", IdentityAccessMode.FeatureGated, ViewOrders);

    public async Task<string?> DescribeOwnerAsync(long ownerId, CancellationToken cancellationToken = default)
    {
        var owner = await users.GetByIdAsync(ownerId, cancellationToken);
        return owner is { IsActive: true } ? owner.DisplayName : null;
    }

    public Task<bool> CanViewAsync(long userId, CancellationToken cancellationToken = default) =>
        permissions.HasPermissionAsync(userId, ViewOrders, cancellationToken);
}
