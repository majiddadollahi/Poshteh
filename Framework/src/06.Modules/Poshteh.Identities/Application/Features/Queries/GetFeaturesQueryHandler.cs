using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Features.Queries;

internal sealed class GetFeaturesQueryHandler(IdentitiesDbContext dbContext) : IQueryHandler<GetFeaturesQuery, IReadOnlyList<FeatureDto>>
{
    public async Task<Result<IReadOnlyList<FeatureDto>>> Handle(GetFeaturesQuery query, CancellationToken cancellationToken = default)
    {
        var features = await dbContext.Features.AsNoTracking()
            .OrderBy(feature => feature.SortOrder)
            .ThenBy(feature => feature.Key)
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<FeatureDto>>(features.Select(IdentitiesReadModels.ToDto).ToList());
    }
}
