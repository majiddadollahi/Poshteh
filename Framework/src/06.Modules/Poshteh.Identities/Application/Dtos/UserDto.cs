namespace Poshteh.Identities.Application.Dtos;

internal sealed record UserDto(
    long Id,
    string UserName,
    string? Email,
    string? PhoneNumber,
    string FirstName,
    string LastName,
    string DisplayName,
    bool IsActive,
    DateTime? RegisteredAt,
    DateTime? LastSignInAt,
    string? ProfilePictureUrl,
    IReadOnlyList<RoleSummaryDto> Roles);
