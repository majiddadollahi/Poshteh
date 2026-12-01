namespace Poshteh.Identities.Registration;

/// <summary>Password policy for managed users. Additional rules: register <c>IIdentityPasswordRule</c> implementations.</summary>
public sealed class IdentitiesPasswordOptions
{
    public int RequiredLength { get; set; } = 12;

    public bool RequireDigit { get; set; } = true;

    public bool RequireLowercase { get; set; } = true;

    public bool RequireUppercase { get; set; } = true;

    public bool RequireNonAlphanumeric { get; set; }

    public int RequiredUniqueChars { get; set; } = 1;
}
