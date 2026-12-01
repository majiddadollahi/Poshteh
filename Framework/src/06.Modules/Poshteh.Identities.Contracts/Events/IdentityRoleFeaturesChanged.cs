using Poshteh.Core.Domain;

namespace Poshteh.Identities.Contracts.Events;

/// <summary>Published in-process after the module transaction commits (best effort; see the module documentation).</summary>
public sealed class IdentityRoleFeaturesChanged(long roleId) : DomainEvent
{
    public long RoleId { get; } = roleId;
}
