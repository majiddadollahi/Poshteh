using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Identities.Application.Dtos;

namespace Poshteh.Identities.Application.Users.Queries;

internal sealed record GetUserRolesQuery(long UserId) : IQuery<IReadOnlyList<RoleDto>>;
