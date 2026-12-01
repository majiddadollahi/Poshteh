namespace Poshteh.Identities.Application.Dtos;

internal sealed record RoleUserDto(long UserId, string UserName, string DisplayName, bool IsActive);
