using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Identities.Application.Dtos;

namespace Poshteh.Identities.Application.RoleFeatures.Queries;

internal sealed record GetRoleFeaturesQuery(long RoleId) : IQuery<IReadOnlyList<FeatureDto>>;
