using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Features.Queries;

internal sealed class GetFeatureByIdQueryHandler(IdentitiesDbContext dbContext) : IQueryHandler<GetFeatureByIdQuery, FeatureDto>
{
    public async Task<Result<FeatureDto>> Handle(GetFeatureByIdQuery query, CancellationToken cancellationToken = default)
    {
        var feature = await dbContext.Features.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Id == query.FeatureId, cancellationToken);
        return feature is null ? Result.Failure<FeatureDto>(IdentitiesErrors.FeatureNotFound) : Result.Success(IdentitiesReadModels.ToDto(feature));
    }
}
