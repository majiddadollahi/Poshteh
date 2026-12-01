using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Roles.Queries;

internal sealed class GetRoleUsersQueryHandler(IdentitiesDbContext dbContext) : IQueryHandler<GetRoleUsersQuery, IReadOnlyList<RoleUserDto>>
{
    public async Task<Result<IReadOnlyList<RoleUserDto>>> Handle(GetRoleUsersQuery query, CancellationToken cancellationToken = default)
    {
        if (!await dbContext.Roles.AnyAsync(role => role.Id == query.RoleId, cancellationToken))
        {
            return Result.Failure<IReadOnlyList<RoleUserDto>>(IdentitiesErrors.RoleNotFound);
        }

        var users = await dbContext.Users.AsNoTracking()
            .Where(user => user.UserRoles.Any(link => link.RoleId == query.RoleId))
            .OrderBy(user => user.UserName)
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<RoleUserDto>>(
            users.Select(user => new RoleUserDto(user.Id, user.UserName ?? string.Empty, user.DisplayName, user.IsActive)).ToList());
    }
}
