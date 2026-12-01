namespace Poshteh.Identities.Application.Dtos;

internal sealed record RoleFeatureSelectionDto(long FeatureId, string Key, string Title, long? ParentId, bool IsEnabled, bool IsSelected);
