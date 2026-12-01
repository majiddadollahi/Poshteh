namespace Poshteh.Identities.Api.Requests;

internal sealed record RoleListRequest(string? Search = null, bool? IsActive = null);
