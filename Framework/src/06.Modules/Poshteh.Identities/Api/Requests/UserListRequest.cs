namespace Poshteh.Identities.Api.Requests;

internal sealed record UserListRequest(string? Search = null, bool? IsActive = null, long? RoleId = null, int Page = 1, int PageSize = 20);
