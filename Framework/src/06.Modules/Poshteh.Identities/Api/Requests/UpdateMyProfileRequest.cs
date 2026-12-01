namespace Poshteh.Identities.Api.Requests;

/// <summary>Profile fields a user may change without re-authenticating. The email has its own endpoint (<c>me/change-email</c>).</summary>
internal sealed record UpdateMyProfileRequest(string FirstName, string LastName, string? PhoneNumber, string? ProfilePictureUrl);
