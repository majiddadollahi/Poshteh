namespace Poshteh.Identities.Contracts.Permissions;

/// <summary>Permission (feature) keys that protect the module's own management APIs.</summary>
public static class IdentityPermissions
{
    public const string UsersView = "Identities.Users.View";
    public const string UsersCreate = "Identities.Users.Create";
    public const string UsersUpdate = "Identities.Users.Update";
    public const string UsersDelete = "Identities.Users.Delete";
    public const string UsersActivate = "Identities.Users.Activate";
    public const string UsersDeactivate = "Identities.Users.Deactivate";
    public const string UsersResetPassword = "Identities.Users.ResetPassword";
    public const string UsersManageRoles = "Identities.Users.ManageRoles";

    public const string RolesView = "Identities.Roles.View";
    public const string RolesCreate = "Identities.Roles.Create";
    public const string RolesUpdate = "Identities.Roles.Update";
    public const string RolesDelete = "Identities.Roles.Delete";
    public const string RolesActivate = "Identities.Roles.Activate";
    public const string RolesDeactivate = "Identities.Roles.Deactivate";
    public const string RolesManageFeatures = "Identities.Roles.ManageFeatures";

    public const string PermissionsView = "Identities.Permissions.View";
    public const string PermissionsCreate = "Identities.Permissions.Create";
    public const string PermissionsUpdate = "Identities.Permissions.Update";
    public const string PermissionsDelete = "Identities.Permissions.Delete";

    public static IReadOnlyList<string> All { get; } =
    [
        UsersView, UsersCreate, UsersUpdate, UsersDelete, UsersActivate, UsersDeactivate, UsersResetPassword, UsersManageRoles,
        RolesView, RolesCreate, RolesUpdate, RolesDelete, RolesActivate, RolesDeactivate, RolesManageFeatures,
        PermissionsView, PermissionsCreate, PermissionsUpdate, PermissionsDelete
    ];
}
