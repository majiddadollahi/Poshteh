using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Roles.Queries;

internal sealed class GetRoleByIdQueryHandler(IdentitiesDbContext dbContext) : IQueryHandler<GetRoleByIdQuery, RoleDto>
{
    public async Task<Result<RoleDto>> Handle(GetRoleByIdQuery query, CancellationToken cancellationToken = default)
    {
        var role = await IdentitiesReadModels.LoadRoleAsync(dbContext, query.RoleId, cancellationToken);
        return role is null ? Result.Failure<RoleDto>(IdentitiesErrors.RoleNotFound) : Result.Success(role);
    }
}
