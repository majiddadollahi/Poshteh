using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Identities.Application.Dtos;

namespace Poshteh.Identities.Application.Features.Queries;

internal sealed record GetFeatureAccessesQuery(long FeatureId) : IQuery<IReadOnlyList<AccessDto>>;
