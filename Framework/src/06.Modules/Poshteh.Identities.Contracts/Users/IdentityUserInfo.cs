namespace Poshteh.Identities.Contracts.Users;

/// <summary>Public view of a user. Never carries a password hash, security stamp or token.</summary>
public sealed record IdentityUserInfo(
    long Id,
    string UserName,
    string? Email,
    string? PhoneNumber,
    string FirstName,
    string LastName,
    string DisplayName,
    bool IsActive,
    DateTime? RegisteredAt,
    DateTime? LastSignInAt);
