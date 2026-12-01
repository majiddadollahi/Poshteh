using Poshteh.Identities.Contracts.Extensibility;
using Poshteh.Identities.Contracts.Permissions;

namespace Poshteh.Identities.Application.Catalog;

/// <summary>
/// The module's own features (the keys that protect its management endpoints). The endpoints themselves are
/// checked by key; endpoint discovery declares them as accesses linked to these keys.
/// </summary>
internal sealed class IdentitiesCatalogContributor : IIdentityPermissionCatalogContributor
{
    public const string ModuleSource = "Poshteh.Identities";
    public const string RootKey = "Identities";
    public const string UsersGroupKey = "Identities.Users";
    public const string RolesGroupKey = "Identities.Roles";
    public const string PermissionsGroupKey = "Identities.Permissions";

    public string Source => ModuleSource;

    public void Contribute(IIdentityPermissionCatalogBuilder builder)
    {
        builder
            .AddFeature(RootKey, "Identity management")
            .AddFeature(UsersGroupKey, "Users", RootKey)
            .AddFeature(IdentityPermissions.UsersView, "View users", UsersGroupKey)
            .AddFeature(IdentityPermissions.UsersCreate, "Create users", UsersGroupKey)
            .AddFeature(IdentityPermissions.UsersUpdate, "Update users", UsersGroupKey)
            .AddFeature(IdentityPermissions.UsersDelete, "Delete users", UsersGroupKey)
            .AddFeature(IdentityPermissions.UsersActivate, "Activate users", UsersGroupKey)
            .AddFeature(IdentityPermissions.UsersDeactivate, "Deactivate users", UsersGroupKey)
            .AddFeature(IdentityPermissions.UsersResetPassword, "Reset user passwords", UsersGroupKey)
            .AddFeature(IdentityPermissions.UsersManageRoles, "Manage user roles", UsersGroupKey)
            .AddFeature(RolesGroupKey, "Roles", RootKey)
            .AddFeature(IdentityPermissions.RolesView, "View roles", RolesGroupKey)
            .AddFeature(IdentityPermissions.RolesCreate, "Create roles", RolesGroupKey)
            .AddFeature(IdentityPermissions.RolesUpdate, "Update roles", RolesGroupKey)
            .AddFeature(IdentityPermissions.RolesDelete, "Delete roles", RolesGroupKey)
            .AddFeature(IdentityPermissions.RolesActivate, "Activate roles", RolesGroupKey)
            .AddFeature(IdentityPermissions.RolesDeactivate, "Deactivate roles", RolesGroupKey)
            .AddFeature(IdentityPermissions.RolesManageFeatures, "Manage role features", RolesGroupKey)
            .AddFeature(PermissionsGroupKey, "Features and accesses", RootKey)
            .AddFeature(IdentityPermissions.PermissionsView, "View features and accesses", PermissionsGroupKey)
            .AddFeature(IdentityPermissions.PermissionsCreate, "Create features and accesses", PermissionsGroupKey)
            .AddFeature(IdentityPermissions.PermissionsUpdate, "Update features and accesses", PermissionsGroupKey)
            .AddFeature(IdentityPermissions.PermissionsDelete, "Delete features and accesses", PermissionsGroupKey);
    }
}
