using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.RoleFeatures.Queries;

internal sealed class GetRoleFeaturesQueryHandler(IdentitiesDbContext dbContext) : IQueryHandler<GetRoleFeaturesQuery, IReadOnlyList<FeatureDto>>
{
    public async Task<Result<IReadOnlyList<FeatureDto>>> Handle(GetRoleFeaturesQuery query, CancellationToken cancellationToken = default)
    {
        if (!await dbContext.Roles.AnyAsync(role => role.Id == query.RoleId, cancellationToken))
        {
            return Result.Failure<IReadOnlyList<FeatureDto>>(IdentitiesErrors.RoleNotFound);
        }

        var features = await dbContext.Features.AsNoTracking()
            .Where(feature => feature.RoleFeatures.Any(link => link.RoleId == query.RoleId))
            .OrderBy(feature => feature.SortOrder)
            .ThenBy(feature => feature.Key)
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<FeatureDto>>(features.Select(IdentitiesReadModels.ToDto).ToList());
    }
}
