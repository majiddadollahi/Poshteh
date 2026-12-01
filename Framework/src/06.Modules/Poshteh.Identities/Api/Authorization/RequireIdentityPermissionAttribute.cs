using Microsoft.AspNetCore.Mvc;

namespace Poshteh.Identities.Api.Authorization;

/// <summary>The action additionally requires one of these <c>IdentityPermissions</c> keys (when permissions are enforced).</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
internal sealed class RequireIdentityPermissionAttribute : TypeFilterAttribute
{
    public RequireIdentityPermissionAttribute(params string[] permissionKeys)
        : base(typeof(IdentityPermissionFilter))
    {
        PermissionKeys = permissionKeys;
        Arguments = [permissionKeys];
    }

    public IReadOnlyList<string> PermissionKeys { get; }
}
