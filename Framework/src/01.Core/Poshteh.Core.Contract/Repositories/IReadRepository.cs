namespace Poshteh.Core.Contract;

/// <summary>
/// Fetches denormalized read models optimized for a specific query, independent of the write model.
/// Bypasses the aggregate entirely — the read side never goes through <see cref="ICommandRepository{TEntity}"/>.
/// </summary>
public interface IReadRepository<TReadModel> where TReadModel : class
{
    const int DefaultPageSize = 100;
    const int MaximumPageSize = 500;

    Task<TReadModel?> GetByIdAsync(long id, CancellationToken cancellationToken = default);

    [Obsolete("Use ListAsync(skip, take, cancellationToken). This overload is capped at 100 rows.")]
    Task<IReadOnlyList<TReadModel>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns one bounded page. <paramref name="take"/> must be between 1 and 500.</summary>
    async Task<IReadOnlyList<TReadModel>> ListAsync(
        int skip,
        int take = DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        ArgumentOutOfRangeException.ThrowIfLessThan(take, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(take, MaximumPageSize);

#pragma warning disable CS0618
        var items = await ListAsync(cancellationToken);
#pragma warning restore CS0618
        return items.Skip(skip).Take(take).ToArray();
    }

    /// <summary>
    /// A no-tracking queryable for use-case-specific shaping (filtering, projection, paging).
    /// Query handlers own their own query shape; this port only owns the storage seam.
    /// </summary>
    IQueryable<TReadModel> Query();
}
