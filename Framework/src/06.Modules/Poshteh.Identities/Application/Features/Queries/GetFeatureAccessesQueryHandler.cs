using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Features.Queries;

internal sealed class GetFeatureAccessesQueryHandler(IdentitiesDbContext dbContext) : IQueryHandler<GetFeatureAccessesQuery, IReadOnlyList<AccessDto>>
{
    public async Task<Result<IReadOnlyList<AccessDto>>> Handle(GetFeatureAccessesQuery query, CancellationToken cancellationToken = default)
    {
        if (!await dbContext.Features.AnyAsync(feature => feature.Id == query.FeatureId, cancellationToken))
        {
            return Result.Failure<IReadOnlyList<AccessDto>>(IdentitiesErrors.FeatureNotFound);
        }

        // Order before projecting: EF cannot translate ordering on a constructor projection.
        var accesses = await IdentitiesReadModels.ProjectAccesses(
                dbContext.Accesses.AsNoTracking()
                    .Where(access => access.FeatureAccesses.Any(link => link.FeatureId == query.FeatureId))
                    .OrderBy(access => access.Key))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<AccessDto>>(accesses);
    }
}
