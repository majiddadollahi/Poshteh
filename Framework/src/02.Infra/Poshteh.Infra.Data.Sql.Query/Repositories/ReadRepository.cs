using Microsoft.EntityFrameworkCore;
using Poshteh.Core.Contract;
using Poshteh.Infra.Data.Sql.Query.DBContexts;

namespace Poshteh.Infra.Data.Sql.Query.Repositories;

public class ReadRepository<TReadModel>(BaseQueryDbContext dbContext) : IReadRepository<TReadModel>
    where TReadModel : class
{
    public Task<TReadModel?> GetByIdAsync(long id, CancellationToken cancellationToken = default) =>
        dbContext.Set<TReadModel>().FindAsync([id], cancellationToken).AsTask();

    [Obsolete("Use ListAsync(skip, take, cancellationToken). This overload is capped at 100 rows.")]
    public Task<IReadOnlyList<TReadModel>> ListAsync(CancellationToken cancellationToken = default) =>
        ListAsync(0, IReadRepository<TReadModel>.DefaultPageSize, cancellationToken);

    public async Task<IReadOnlyList<TReadModel>> ListAsync(
        int skip,
        int take = IReadRepository<TReadModel>.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        ArgumentOutOfRangeException.ThrowIfLessThan(take, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(take, IReadRepository<TReadModel>.MaximumPageSize);

        return await Query()
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public IQueryable<TReadModel> Query() => dbContext.Set<TReadModel>().AsNoTracking();
}
