using Poshteh.Identities.Contracts.Extensibility;

namespace Poshteh.Identities.Api.Requests;

internal sealed record UpdateAccessRequest(string Title, string HttpMethod, string RoutePattern, IdentityAccessMode Mode, bool IsEnabled = true);
