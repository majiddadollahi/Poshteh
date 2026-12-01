using Microsoft.AspNetCore.Identity;

namespace Poshteh.Identities.Domain.Users;

/// <summary>
/// A managed user. Built on ASP.NET Core Identity (the documented exception to the module's
/// "no framework types in the domain" rule) so password hashing, lockout and stamps stay standard.
/// </summary>
internal sealed class User : IdentityUser<long>
{
    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime? RegisteredAt { get; set; }

    public DateTime? LastSignInAt { get; set; }

    public string? ProfilePictureUrl { get; set; }

    public ICollection<UserRole> UserRoles { get; } = new List<UserRole>();

    public string DisplayName
    {
        get
        {
            var fullName = $"{FirstName} {LastName}".Trim();
            return fullName.Length > 0 ? fullName : UserName ?? string.Empty;
        }
    }
}
