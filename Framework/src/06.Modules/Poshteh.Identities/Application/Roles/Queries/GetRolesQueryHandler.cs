using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Roles.Queries;

internal sealed class GetRolesQueryHandler(IdentitiesDbContext dbContext) : IQueryHandler<GetRolesQuery, IReadOnlyList<RoleDto>>
{
    public async Task<Result<IReadOnlyList<RoleDto>>> Handle(GetRolesQuery query, CancellationToken cancellationToken = default)
    {
        var roles = dbContext.Roles.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            roles = roles.Where(role => role.Name!.Contains(search) || (role.Description != null && role.Description.Contains(search)));
        }

        if (query.IsActive is { } isActive)
        {
            roles = roles.Where(role => role.IsActive == isActive);
        }

        var items = await roles
            .OrderBy(role => role.Name)
            .Select(role => new RoleDto(role.Id, role.Name!, role.Description, role.IsSystemRole, role.IsActive, role.UserRoles.Count))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<RoleDto>>(items);
    }
}
