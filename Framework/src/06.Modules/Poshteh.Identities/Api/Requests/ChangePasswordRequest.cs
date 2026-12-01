namespace Poshteh.Identities.Api.Requests;

internal sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);
