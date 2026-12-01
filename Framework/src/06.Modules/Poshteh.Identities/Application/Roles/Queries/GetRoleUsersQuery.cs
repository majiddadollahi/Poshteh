using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Identities.Application.Dtos;

namespace Poshteh.Identities.Application.Roles.Queries;

internal sealed record GetRoleUsersQuery(long RoleId) : IQuery<IReadOnlyList<RoleUserDto>>;
