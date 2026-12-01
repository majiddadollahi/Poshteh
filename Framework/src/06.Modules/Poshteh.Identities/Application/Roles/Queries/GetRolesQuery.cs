using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Identities.Application.Dtos;

namespace Poshteh.Identities.Application.Roles.Queries;

internal sealed record GetRolesQuery(string? Search, bool? IsActive) : IQuery<IReadOnlyList<RoleDto>>;
