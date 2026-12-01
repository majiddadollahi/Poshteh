using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Domain.Features;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Features.Queries;

internal sealed class GetFeatureTreeQueryHandler(IdentitiesDbContext dbContext) : IQueryHandler<GetFeatureTreeQuery, IReadOnlyList<FeatureTreeNodeDto>>
{
    public async Task<Result<IReadOnlyList<FeatureTreeNodeDto>>> Handle(GetFeatureTreeQuery query, CancellationToken cancellationToken = default)
    {
        var features = await dbContext.Features.AsNoTracking().ToListAsync(cancellationToken);
        return Result.Success(BuildTree(features));
    }

    internal static IReadOnlyList<FeatureTreeNodeDto> BuildTree(IReadOnlyCollection<Feature> features)
    {
        var byParent = features.ToLookup(feature => feature.ParentId);

        IReadOnlyList<FeatureTreeNodeDto> Children(long? parentId) =>
            byParent[parentId]
                .OrderBy(feature => feature.SortOrder)
                .ThenBy(feature => feature.Key, StringComparer.Ordinal)
                .Select(feature => new FeatureTreeNodeDto(feature.Id, feature.Key, feature.Title, feature.IsEnabled,
                    feature.IsDependent, feature.SortOrder, feature.IsOrphaned, Children(feature.Id)))
                .ToList();

        return Children(null);
    }
}
