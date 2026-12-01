using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Poshteh.Core.Contract;
using Poshteh.Core.Domain;
using Poshteh.Identities.Contracts.Extensibility;
using Poshteh.Identities.Infrastructure.Caching;
using Poshteh.Shared.Kernel.Time;

namespace Poshteh.Identities.Infrastructure.Persistence;

/// <summary>
/// Runs a write use case in one explicit transaction on <see cref="IdentitiesDbContext"/> (inside the
/// execution strategy, so it works with <c>EnableRetryOnFailure</c>). Changes that affect permissions bump the
/// access stamp in the same transaction. Events and audit entries are delivered only after a successful
/// commit, best effort (see ADR-11).
/// </summary>
internal sealed partial class IdentitiesWriteScope(
    IdentitiesDbContext dbContext,
    AccessCache accessCache,
    IIdentityAuditSink auditSink,
    IClock clock,
    ILogger<IdentitiesWriteScope> logger,
    IDomainEventDispatcher? eventDispatcher = null)
{
    private readonly List<IDomainEvent> _events = [];
    private readonly List<IdentityAuditEntry> _audits = [];
    private bool _accessChanged;

    public IdentitiesDbContext Db => dbContext;

    public DateTime UtcNow => clock.UtcNow.UtcDateTime;

    public void Raise(IDomainEvent domainEvent) => _events.Add(domainEvent);

    public void Audit(string action, long? actorUserId, string targetType, object targetId, IReadOnlyDictionary<string, string?>? details = null) =>
        _audits.Add(new IdentityAuditEntry(action, actorUserId, targetType, Convert.ToString(targetId, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty, clock.UtcNow.UtcDateTime, details));

    /// <summary>Marks that the use case changes who can access what (roles, features, accesses, memberships, activation).</summary>
    public void MarkAccessChanged() => _accessChanged = true;

    public async Task<Result<T>> ExecuteAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken)
    {
        Result<T>? result = null;
        var strategy = dbContext.Database.CreateExecutionStrategy();

        await strategy.ExecuteAsync(async () =>
        {
            // A retried attempt starts from a clean slate.
            dbContext.ChangeTracker.Clear();
            _events.Clear();
            _audits.Clear();
            _accessChanged = false;

            await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
            result = await work(cancellationToken);
            if (result.IsFailure)
            {
                await transaction.RollbackAsync(cancellationToken);
                return;
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            if (_accessChanged)
            {
                await dbContext.Database.ExecuteSqlRawAsync(
                    "UPDATE [identity].[AccessStamps] SET [Version] = [Version] + 1 WHERE [Id] = 1",
                    cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        });

        if (result!.IsSuccess)
        {
            if (_accessChanged)
            {
                accessCache.InvalidateLocal();
            }

            await PublishAfterCommitAsync(cancellationToken);
        }

        return result;
    }

    public async Task<Result> ExecuteAsync(Func<CancellationToken, Task<Result>> work, CancellationToken cancellationToken)
    {
        var result = await ExecuteAsync<bool>(
            async token =>
            {
                var inner = await work(token);
                return inner.IsSuccess ? Result.Success(true) : Result.Failure<bool>(inner.Error);
            },
            cancellationToken);

        return result.IsSuccess ? Result.Success() : Result.Failure(result.Error);
    }

    private async Task PublishAfterCommitAsync(CancellationToken cancellationToken)
    {
        if (eventDispatcher is not null && _events.Count > 0)
        {
            try
            {
                await eventDispatcher.DispatchAsync(_events.ToArray(), cancellationToken);
            }
            catch (Exception exception)
            {
                LogEventDispatchFailed(logger, exception);
            }
        }

        foreach (var entry in _audits)
        {
            try
            {
                await auditSink.RecordAsync(entry, cancellationToken);
            }
            catch (Exception exception)
            {
                LogAuditFailed(logger, exception, entry.Action);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Identities: one or more event handlers failed after a successful commit.")]
    private static partial void LogEventDispatchFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Identities: the audit sink failed for {Action} after a successful commit.")]
    private static partial void LogAuditFailed(ILogger logger, Exception exception, string action);
}
