namespace Poshteh.Identities.Api.Requests;

internal sealed record ChangeEmailRequest(string CurrentPassword, string? NewEmail);
