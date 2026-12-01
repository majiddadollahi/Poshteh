namespace Poshteh.Identities.Api.Requests;

internal sealed record CreateUserRequest(
    string UserName,
    string Password,
    string FirstName,
    string LastName,
    string? Email,
    string? PhoneNumber,
    IReadOnlyList<long>? RoleIds);
