namespace Poshteh.Identities.Application.Dtos;

internal sealed record UserListItemDto(
    long Id,
    string UserName,
    string? Email,
    string? PhoneNumber,
    string DisplayName,
    bool IsActive,
    DateTime? RegisteredAt,
    DateTime? LastSignInAt,
    IReadOnlyList<string> Roles);
