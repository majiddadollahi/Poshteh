namespace Poshteh.Identities.Application.Dtos;

internal sealed record FeatureTreeNodeDto(
    long Id,
    string Key,
    string Title,
    bool IsEnabled,
    bool IsDependent,
    int SortOrder,
    bool IsOrphaned,
    IReadOnlyList<FeatureTreeNodeDto> Children);
