using Microsoft.AspNetCore.Identity;
using Poshteh.Identities.Domain.Features;
using Poshteh.Identities.Domain.Users;

namespace Poshteh.Identities.Domain.Roles;

internal sealed class Role : IdentityRole<long>
{
    public string? Description { get; set; }

    /// <summary>System roles (e.g. the administrator role) cannot be renamed or deleted.</summary>
    public bool IsSystemRole { get; set; }

    /// <summary>An inactive role grants nothing, including the administrator role.</summary>
    public bool IsActive { get; set; } = true;

    public ICollection<UserRole> UserRoles { get; } = new List<UserRole>();

    public ICollection<RoleFeature> RoleFeatures { get; } = new List<RoleFeature>();
}
