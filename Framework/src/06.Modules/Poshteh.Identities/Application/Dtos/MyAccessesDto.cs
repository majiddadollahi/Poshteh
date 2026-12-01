namespace Poshteh.Identities.Application.Dtos;

internal sealed record MyAccessesDto(long UserId, bool IsAdministrator, bool IsDeveloper, IReadOnlyList<string> Permissions, long Version);
