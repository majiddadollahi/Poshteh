using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Application.Dtos;

namespace Poshteh.Identities.Application.Users.Commands;

/// <summary>The signed-in user updates their own profile. The email is not part of it: see <see cref="ChangeMyEmailCommand"/>.</summary>
internal sealed record UpdateMyProfileCommand(
    long ActorUserId,
    string FirstName,
    string LastName,
    string? PhoneNumber,
    string? ProfilePictureUrl) : IdentityCommand<UserDto>(ActorUserId);
