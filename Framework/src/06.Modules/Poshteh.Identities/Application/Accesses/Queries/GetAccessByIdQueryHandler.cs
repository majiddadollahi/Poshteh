using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Accesses.Queries;

internal sealed class GetAccessByIdQueryHandler(IdentitiesDbContext dbContext) : IQueryHandler<GetAccessByIdQuery, AccessDto>
{
    public async Task<Result<AccessDto>> Handle(GetAccessByIdQuery query, CancellationToken cancellationToken = default)
    {
        var access = await IdentitiesReadModels.ProjectAccesses(dbContext.Accesses.AsNoTracking().Where(candidate => candidate.Id == query.AccessId))
            .FirstOrDefaultAsync(cancellationToken);
        return access is null ? Result.Failure<AccessDto>(IdentitiesErrors.AccessNotFound) : Result.Success(access);
    }
}
