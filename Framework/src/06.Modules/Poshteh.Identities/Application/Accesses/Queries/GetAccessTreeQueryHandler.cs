using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Accesses.Queries;

/// <summary>The whole catalog grouped by source; read once per request (the table is small and cached by the client).</summary>
internal sealed class GetAccessTreeQueryHandler(IdentitiesDbContext dbContext) : IQueryHandler<GetAccessTreeQuery, IReadOnlyList<AccessSourceNodeDto>>
{
    public async Task<Result<IReadOnlyList<AccessSourceNodeDto>>> Handle(GetAccessTreeQuery query, CancellationToken cancellationToken = default)
    {
        var accesses = await IdentitiesReadModels.ProjectAccesses(dbContext.Accesses.AsNoTracking()).ToListAsync(cancellationToken);

        var tree = accesses
            .GroupBy(access => access.Source ?? string.Empty, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => new AccessSourceNodeDto(
                group.Key,
                group.OrderBy(access => access.RoutePattern, StringComparer.OrdinalIgnoreCase).ThenBy(access => access.HttpMethod, StringComparer.Ordinal).ToList()))
            .ToList();

        return Result.Success<IReadOnlyList<AccessSourceNodeDto>>(tree);
    }
}
