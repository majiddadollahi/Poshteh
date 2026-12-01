namespace Poshteh.Identities.Contracts.Users;

/// <summary>Input for <see cref="IIdentityAccountService.CreateAccountAsync"/>.</summary>
public sealed record CreateIdentityAccountRequest(
    string UserName,
    string Password,
    string FirstName,
    string LastName,
    string? Email = null,
    string? PhoneNumber = null,
    IReadOnlyList<string>? RoleNames = null);
