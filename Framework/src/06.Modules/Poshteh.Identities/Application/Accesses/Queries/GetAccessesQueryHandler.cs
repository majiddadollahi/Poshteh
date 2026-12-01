using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Contracts.Common;
using Poshteh.Identities.Infrastructure.Persistence;
using Poshteh.Identities.Registration;

namespace Poshteh.Identities.Application.Accesses.Queries;

internal sealed class GetAccessesQueryHandler(IdentitiesDbContext dbContext, IOptions<IdentitiesOptions> options)
    : IQueryHandler<GetAccessesQuery, IdentityPage<AccessDto>>
{
    public async Task<Result<IdentityPage<AccessDto>>> Handle(GetAccessesQuery query, CancellationToken cancellationToken = default)
    {
        var page = IdentitiesReadModels.ClampPage(query.Page);
        var pageSize = IdentitiesReadModels.ClampPageSize(query.PageSize, options.Value.MaxPageSize);

        var accesses = dbContext.Accesses.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            accesses = accesses.Where(access => access.Key.Contains(search) || access.Title.Contains(search) || access.RoutePattern.Contains(search));
        }

        if (!string.IsNullOrWhiteSpace(query.Source))
        {
            var source = query.Source.Trim();
            accesses = accesses.Where(access => access.Source == source);
        }

        if (query.Mode is { } mode)
        {
            accesses = accesses.Where(access => access.Mode == mode);
        }

        var total = await accesses.CountAsync(cancellationToken);
        var items = await IdentitiesReadModels.ProjectAccesses(accesses.OrderBy(access => access.Key).Skip((page - 1) * pageSize).Take(pageSize))
            .ToListAsync(cancellationToken);

        return Result.Success(new IdentityPage<AccessDto>(items, total, page, pageSize));
    }
}
