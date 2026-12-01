namespace Poshteh.Identities.Contracts.Permissions;

/// <summary>Result of <see cref="IIdentityPermissionService.CheckEndpointAccessAsync"/>.</summary>
public enum IdentityEndpointAccessDecision
{
    /// <summary>No enabled access is registered for this method and route; the host decides (fail-closed is recommended).</summary>
    NotRegistered = 0,
    Allowed = 1,
    Denied = 2
}
