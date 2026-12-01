using Poshteh.Core.Domain;

namespace Poshteh.Identities.Domain;

/// <summary>
/// Stable error codes. The HTTP status comes from the code's suffix through <c>ApiErrorStatusCodes</c>
/// (NotFound → 404, Unauthorized → 401, Forbidden → 403, Conflict/AlreadyExists → 409, anything else → 400).
/// </summary>
internal static class IdentitiesErrors
{
    public static readonly Error UserNotFound = new("Identities.User.NotFound");
    public static readonly Error RoleNotFound = new("Identities.Role.NotFound");
    public static readonly Error FeatureNotFound = new("Identities.Feature.NotFound");
    public static readonly Error ParentFeatureNotFound = new("Identities.Feature.ParentNotFound");
    public static readonly Error AccessNotFound = new("Identities.Access.NotFound");

    public static readonly Error UserAlreadyExists = new("Identities.User.AlreadyExists");
    public static readonly Error EmailAlreadyExists = new("Identities.User.EmailAlreadyExists");
    public static readonly Error RoleAlreadyExists = new("Identities.Role.AlreadyExists");
    public static readonly Error FeatureAlreadyExists = new("Identities.Feature.AlreadyExists");
    public static readonly Error AccessAlreadyExists = new("Identities.Access.AlreadyExists");

    public static readonly Error LastAdministrator = new("Identities.User.LastAdministrator.Conflict");
    public static readonly Error LastDeveloper = new("Identities.User.LastDeveloper.Conflict");
    public static readonly Error SystemRoleProtected = new("Identities.Role.SystemRole.Conflict");
    public static readonly Error FeatureHasChildren = new("Identities.Feature.HasChildren.Conflict");
    public static readonly Error FeatureCircularParent = new("Identities.Feature.CircularParent");

    public static readonly Error Unauthorized = new("Identities.Auth.Unauthorized");
    public static readonly Error Forbidden = new("Identities.Permission.Forbidden");
    public static readonly Error AdministratorRoleForbidden = new("Identities.Permission.AdministratorRole.Forbidden");
    public static readonly Error DeveloperRoleForbidden = new("Identities.Permission.DeveloperRole.Forbidden");
    public static readonly Error RoleEscalationForbidden = new("Identities.Permission.RoleEscalation.Forbidden");
    public static readonly Error FeatureEscalationForbidden = new("Identities.Permission.FeatureEscalation.Forbidden");
    public static readonly Error UserManagementForbidden = new("Identities.Permission.UserManagement.Forbidden");
    public static readonly Error UserFeatureEscalationForbidden = new("Identities.Permission.UserFeatureEscalation.Forbidden");
    public static readonly Error PermissionAdministrationForbidden = new("Identities.Permission.Administration.Forbidden");
    public static readonly Error SelfRoleChangeForbidden = new("Identities.Permission.SelfRoleChange.Forbidden");
    public static readonly Error SelfPasswordResetForbidden = new("Identities.Permission.SelfPasswordReset.Forbidden");

    public static readonly Error InitialSetupDisabled = new("Identities.Initial.Disabled.Forbidden");
    public static readonly Error InitialSetupKeyInvalid = new("Identities.Initial.InvalidSetupKey.Forbidden");
    public static readonly Error InitialDatabaseNotMigrated = new("Identities.Initial.DatabaseNotMigrated.Conflict");

    /// <summary>Args: existing users, roles, features, accesses.</summary>
    public const string AlreadyInitializedCode = "Identities.Initial.AlreadyInitialized.Conflict";

    public static readonly Error InvalidUserName = new("Identities.User.InvalidUserName");
    public static readonly Error InvalidEmail = new("Identities.User.InvalidEmail");
    public static readonly Error PasswordMismatch = new("Identities.User.PasswordMismatch");
    public static readonly Error UserInactive = new("Identities.User.Inactive");

    public const string PasswordInvalidCode = "Identities.User.PasswordInvalid";
    public const string PasswordRulePrefix = "Identities.Password.";
    public const string OperationFailedCode = "Identities.OperationFailed";
}
