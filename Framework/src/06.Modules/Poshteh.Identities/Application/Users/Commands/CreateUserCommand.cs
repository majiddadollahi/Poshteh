using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Application.Dtos;

namespace Poshteh.Identities.Application.Users.Commands;

internal sealed record CreateUserCommand(
    long ActorUserId,
    string UserName,
    string Password,
    string FirstName,
    string LastName,
    string? Email,
    string? PhoneNumber,
    IReadOnlyList<long>? RoleIds) : IdentityCommand<UserDto>(ActorUserId);
