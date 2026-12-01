using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Identities.Application.Dtos;

namespace Poshteh.Identities.Application.Users.Queries;

internal sealed record GetUserByIdQuery(long UserId) : IQuery<UserDto>;
