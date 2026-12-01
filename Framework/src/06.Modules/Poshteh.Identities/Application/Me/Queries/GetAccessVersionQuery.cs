using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Identities.Application.Dtos;

namespace Poshteh.Identities.Application.Me.Queries;

/// <summary>A cheap call a client can poll to know when to refetch <c>me/accesses</c>.</summary>
internal sealed record GetAccessVersionQuery : IQuery<AccessVersionDto>;
