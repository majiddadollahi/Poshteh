namespace Poshteh.Identities.Application.Dtos;

internal sealed record RoleDto(long Id, string Name, string? Description, bool IsSystemRole, bool IsActive, int UserCount);
