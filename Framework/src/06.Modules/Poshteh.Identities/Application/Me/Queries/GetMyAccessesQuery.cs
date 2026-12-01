using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Identities.Application.Dtos;

namespace Poshteh.Identities.Application.Me.Queries;

internal sealed record GetMyAccessesQuery(long UserId) : IQuery<MyAccessesDto>;
