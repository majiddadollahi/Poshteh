using Poshteh.Identities.Contracts.Extensibility;

namespace Poshteh.Identities.Application.Catalog;

internal sealed record AccessDeclaration(
    string Key,
    string Title,
    string HttpMethod,
    string RoutePattern,
    IdentityAccessMode Mode,
    IReadOnlyList<string> FeatureKeys,
    string Source);
