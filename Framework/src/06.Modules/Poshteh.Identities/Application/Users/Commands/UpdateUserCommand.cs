using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Application.Dtos;

namespace Poshteh.Identities.Application.Users.Commands;

/// <summary>An administrator updates a user's profile fields, including the email. The <c>me</c> endpoints use <see cref="UpdateMyProfileCommand"/>.</summary>
internal sealed record UpdateUserCommand(
    long ActorUserId,
    long UserId,
    string FirstName,
    string LastName,
    string? Email,
    string? PhoneNumber,
    string? ProfilePictureUrl) : IdentityCommand<UserDto>(ActorUserId);
