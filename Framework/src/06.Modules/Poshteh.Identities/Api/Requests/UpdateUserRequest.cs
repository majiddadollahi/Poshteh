namespace Poshteh.Identities.Api.Requests;

internal sealed record UpdateUserRequest(string FirstName, string LastName, string? Email, string? PhoneNumber, string? ProfilePictureUrl);
