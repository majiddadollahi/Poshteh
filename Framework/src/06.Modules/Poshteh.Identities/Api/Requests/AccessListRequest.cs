using Poshteh.Identities.Contracts.Extensibility;

namespace Poshteh.Identities.Api.Requests;

internal sealed record AccessListRequest(string? Search = null, string? Source = null, IdentityAccessMode? Mode = null, int Page = 1, int PageSize = 20);
