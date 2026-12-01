using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Users.Queries;

internal sealed class GetUserRolesQueryHandler(IdentitiesDbContext dbContext) : IQueryHandler<GetUserRolesQuery, IReadOnlyList<RoleDto>>
{
    public async Task<Result<IReadOnlyList<RoleDto>>> Handle(GetUserRolesQuery query, CancellationToken cancellationToken = default)
    {
        if (!await dbContext.Users.AnyAsync(user => user.Id == query.UserId, cancellationToken))
        {
            return Result.Failure<IReadOnlyList<RoleDto>>(IdentitiesErrors.UserNotFound);
        }

        var roles = await dbContext.Roles.AsNoTracking()
            .Where(role => role.UserRoles.Any(link => link.UserId == query.UserId))
            .OrderBy(role => role.Name)
            .Select(role => new RoleDto(role.Id, role.Name!, role.Description, role.IsSystemRole, role.IsActive, role.UserRoles.Count))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<RoleDto>>(roles);
    }
}
