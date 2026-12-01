namespace Poshteh.Identities.Api.Requests;

internal sealed record InitialSetupRequest(
    string SetupKey,
    string UserName,
    string Password,
    string FirstName,
    string LastName,
    string? Email,
    string? PhoneNumber);
