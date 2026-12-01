using Poshteh.Identities.Contracts.Extensibility;

namespace Poshteh.Identities.Api.Requests;

internal sealed record CreateAccessRequest(string Key, string Title, string HttpMethod, string RoutePattern, IdentityAccessMode Mode, bool IsEnabled = true);
