namespace Poshteh.Identities.Application.Dtos;

internal sealed record UserSearchResultDto(long Id, string UserName, string DisplayName, string? Email);
