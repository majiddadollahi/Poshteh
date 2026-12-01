using System.Diagnostics.CodeAnalysis;

namespace Poshteh.Core.Domain;

public interface IUnitOfWork
{
    Task<int> CommitAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Discards state accumulated by a failed command. The default keeps existing custom implementations
    /// source-compatible; persistence adapters with tracked state should override it.
    /// </summary>
    Task RollbackAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
