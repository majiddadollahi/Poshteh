using Microsoft.AspNetCore.Identity;
using Poshteh.Identities.Domain.Roles;

namespace Poshteh.Identities.Domain.Users;

internal sealed class UserRole : IdentityUserRole<long>
{
    public User User { get; set; } = null!;

    public Role Role { get; set; } = null!;
}
