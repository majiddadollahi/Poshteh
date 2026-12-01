using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.RoleFeatures.Queries;

internal sealed class GetRoleFeatureSelectionQueryHandler(IdentitiesDbContext dbContext)
    : IQueryHandler<GetRoleFeatureSelectionQuery, IReadOnlyList<RoleFeatureSelectionDto>>
{
    public async Task<Result<IReadOnlyList<RoleFeatureSelectionDto>>> Handle(GetRoleFeatureSelectionQuery query, CancellationToken cancellationToken = default)
    {
        if (!await dbContext.Roles.AnyAsync(role => role.Id == query.RoleId, cancellationToken))
        {
            return Result.Failure<IReadOnlyList<RoleFeatureSelectionDto>>(IdentitiesErrors.RoleNotFound);
        }

        var selection = await dbContext.Features.AsNoTracking()
            .Where(feature => !feature.IsOrphaned)
            .OrderBy(feature => feature.SortOrder)
            .ThenBy(feature => feature.Key)
            .Select(feature => new RoleFeatureSelectionDto(
                feature.Id,
                feature.Key,
                feature.Title,
                feature.ParentId,
                feature.IsEnabled,
                feature.RoleFeatures.Any(link => link.RoleId == query.RoleId)))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<RoleFeatureSelectionDto>>(selection);
    }
}
