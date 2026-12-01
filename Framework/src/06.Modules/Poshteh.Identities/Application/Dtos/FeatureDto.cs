namespace Poshteh.Identities.Application.Dtos;

internal sealed record FeatureDto(
    long Id,
    string Key,
    string Title,
    bool IsEnabled,
    long? ParentId,
    bool IsDependent,
    int SortOrder,
    string? Source,
    bool IsOrphaned);
