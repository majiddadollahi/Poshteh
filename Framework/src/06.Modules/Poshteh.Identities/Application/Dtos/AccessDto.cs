using Poshteh.Identities.Contracts.Extensibility;

namespace Poshteh.Identities.Application.Dtos;

internal sealed record AccessDto(
    long Id,
    string Key,
    string Title,
    string? Source,
    string HttpMethod,
    string RoutePattern,
    IdentityAccessMode Mode,
    bool IsEnabled,
    bool IsOrphaned,
    IReadOnlyList<long> FeatureIds);
