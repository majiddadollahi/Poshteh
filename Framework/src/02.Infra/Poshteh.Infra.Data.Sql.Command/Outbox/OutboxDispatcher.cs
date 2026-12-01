using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Poshteh.Core.Contract.Outbox;
using Poshteh.Core.Domain;
using Poshteh.Infra.Data.Sql.Command.DBContexts;

namespace Poshteh.Infra.Data.Sql.Command.Outbox;

/// <summary>
/// One round of Outbox delivery. Safe to run from several instances at once:
/// <list type="number">
/// <item>due rows are claimed with a single conditional <c>UPDATE</c> that sets a lease (<c>LockId</c>,
/// <c>LockedUntil</c>); the condition is re-checked on the row itself, so a row goes to one instance only;</item>
/// <item>each claimed row is delivered to its <see cref="IOutboxEventHandler{TEvent}"/>s in a fresh DI scope;</item>
/// <item>the outcome is written only while the lease is still ours (<c>WHERE LockId = @lock</c>).</item>
/// </list>
/// Works with any relational EF Core provider (uses <c>ExecuteUpdate</c>/<c>ExecuteDelete</c>, no provider SQL).
/// Normally driven by <see cref="OutboxProcessor"/>; can also be called directly (tests, custom schedulers).
/// </summary>
public sealed partial class OutboxDispatcher(
    BaseCommandDbContext dbContext,
    IServiceScopeFactory scopeFactory,
    OutboxEventTypeRegistry registry,
    IOptions<OutboxOptions> options,
    TimeProvider timeProvider,
    ILogger<OutboxDispatcher> logger)
{
    public const int MaxErrorLength = 2000;

    private OutboxOptions Options => options.Value;

    private DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    /// <summary>Claims up to <see cref="OutboxOptions.BatchSize"/> due rows and delivers them. Returns how many were claimed.</summary>
    public async Task<int> ProcessBatchAsync(CancellationToken cancellationToken = default)
    {
        var events = dbContext.OutBoxEventItems;
        var now = UtcNow;

        var candidates = await events.AsNoTracking()
            .Where(item => item.Status == OutboxEventStatus.Pending && item.NextAttemptOn <= now &&
                           (item.LockedUntil == null || item.LockedUntil < now))
            .OrderBy(item => item.OccurredOn)
            .Select(item => item.EventId)
            .Take(Options.BatchSize)
            .ToListAsync(cancellationToken);

        if (candidates.Count == 0)
        {
            return 0;
        }

        // The availability condition is repeated in the UPDATE: when two instances race for the same row, the
        // database evaluates it against the row it locks, so only the first one sets its lease.
        var lockId = Guid.NewGuid();
        var lockedUntil = now + Options.LeaseDuration;
        await events
            .Where(item => candidates.Contains(item.EventId) && item.Status == OutboxEventStatus.Pending &&
                           (item.LockedUntil == null || item.LockedUntil < now))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.LockId, lockId)
                .SetProperty(item => item.LockedUntil, lockedUntil), cancellationToken);

        var claimed = await events.AsNoTracking()
            .Where(item => item.LockId == lockId)
            .OrderBy(item => item.OccurredOn)
            .ToListAsync(cancellationToken);

        try
        {
            foreach (var item in claimed)
            {
                await DeliverAsync(item, lockId, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Shutting down: hand the rest of the batch back now instead of after the lease expires.
            await events
                .Where(item => item.LockId == lockId && item.Status == OutboxEventStatus.Pending)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(item => item.LockId, (Guid?)null)
                    .SetProperty(item => item.LockedUntil, (DateTime?)null), CancellationToken.None);
            throw;
        }

        return claimed.Count;
    }

    /// <summary>Deletes processed rows older than <see cref="OutboxOptions.RetentionPeriod"/>. Dead-lettered rows are kept.</summary>
    public Task<int> DeleteProcessedAsync(CancellationToken cancellationToken = default)
    {
        var cutoff = UtcNow - Options.RetentionPeriod;
        return dbContext.OutBoxEventItems
            .Where(item => item.Status == OutboxEventStatus.Processed && item.ProcessedOn < cutoff)
            .ExecuteDeleteAsync(cancellationToken);
    }

    private async Task DeliverAsync(OutBoxEventItem item, Guid lockId, CancellationToken cancellationToken)
    {
        if (!registry.TryResolve(item.EventTypeName, out var eventType))
        {
            await DeadLetterAsync(item, lockId,
                $"Event name '{item.EventTypeName}' is not registered with the Outbox processor (OutboxOptions.AddEventsFrom / AddEvent).");
            return;
        }

        object domainEvent;
        try
        {
            domainEvent = JsonSerializer.Deserialize(item.EventPayload, eventType)
                          ?? throw new JsonException("The payload is the JSON null literal.");
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException or InvalidOperationException)
        {
            await DeadLetterAsync(item, lockId, $"The payload cannot be read as {eventType}: {exception.Message}");
            return;
        }

        var context = new OutboxEventContext(
            item.EventId,
            item.EventTypeName,
            item.OccurredOn,
            item.RetryCount + 1,
            string.IsNullOrEmpty(item.TraceId) ? null : item.TraceId);

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await HandlerInvoker.For(eventType).InvokeAsync(scope.ServiceProvider, domainEvent, context, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            await FailAsync(item, lockId, exception);
            return;
        }

        var now = UtcNow;
        var updated = await dbContext.OutBoxEventItems
            .Where(row => row.EventId == item.EventId && row.LockId == lockId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.Status, OutboxEventStatus.Processed)
                .SetProperty(row => row.ProcessedOn, now)
                .SetProperty(row => row.LastError, (string?)null)
                .SetProperty(row => row.LockId, (Guid?)null)
                .SetProperty(row => row.LockedUntil, (DateTime?)null), CancellationToken.None);

        if (updated == 0)
        {
            LogLeaseLost(item.EventId, item.EventTypeName);
        }
    }

    private async Task FailAsync(OutBoxEventItem item, Guid lockId, Exception exception)
    {
        var attempts = item.RetryCount + 1;
        var deadLetter = attempts >= Options.MaxAttempts;
        var nextAttempt = UtcNow + RetryDelay(attempts);
        var error = Truncate($"{exception.GetType().FullName}: {exception.Message}");

        await dbContext.OutBoxEventItems
            .Where(row => row.EventId == item.EventId && row.LockId == lockId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.RetryCount, attempts)
                .SetProperty(row => row.LastError, error)
                .SetProperty(row => row.NextAttemptOn, nextAttempt)
                .SetProperty(row => row.Status, deadLetter ? OutboxEventStatus.DeadLettered : OutboxEventStatus.Pending)
                .SetProperty(row => row.LockId, (Guid?)null)
                .SetProperty(row => row.LockedUntil, (DateTime?)null), CancellationToken.None);

        if (deadLetter)
        {
            LogDeadLettered(exception, item.EventId, item.EventTypeName, attempts);
        }
        else
        {
            LogHandlerFailed(exception, item.EventId, item.EventTypeName, attempts, nextAttempt);
        }
    }

    private async Task DeadLetterAsync(OutBoxEventItem item, Guid lockId, string reason)
    {
        var error = Truncate(reason);
        await dbContext.OutBoxEventItems
            .Where(row => row.EventId == item.EventId && row.LockId == lockId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.Status, OutboxEventStatus.DeadLettered)
                .SetProperty(row => row.LastError, error)
                .SetProperty(row => row.LockId, (Guid?)null)
                .SetProperty(row => row.LockedUntil, (DateTime?)null), CancellationToken.None);

        LogRejected(item.EventId, reason);
    }

    /// <summary>Exponential backoff: base, 2×base, 4×base, … capped at <see cref="OutboxOptions.MaxRetryDelay"/>.</summary>
    internal TimeSpan RetryDelay(int failedAttempts)
    {
        var factor = Math.Pow(2, Math.Min(failedAttempts - 1, 30));
        var ticks = Math.Min(Options.MaxRetryDelay.Ticks, Options.BaseRetryDelay.Ticks * factor);
        return TimeSpan.FromTicks((long)ticks);
    }

    private static string Truncate(string value) => value.Length <= MaxErrorLength ? value : value[..MaxErrorLength];

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox event {EventId} ({EventName}) failed on attempt {Attempt}; next attempt at {NextAttempt:o}.")]
    private partial void LogHandlerFailed(Exception exception, Guid eventId, string eventName, int attempt, DateTime nextAttempt);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox event {EventId} ({EventName}) was dead-lettered after {Attempt} attempts.")]
    private partial void LogDeadLettered(Exception exception, Guid eventId, string eventName, int attempt);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox event {EventId} was dead-lettered: {Reason}")]
    private partial void LogRejected(Guid eventId, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox event {EventId} ({EventName}) was delivered after its lease expired; another instance may deliver it again. Increase OutboxOptions.LeaseDuration.")]
    private partial void LogLeaseLost(Guid eventId, string eventName);

    /// <summary>Calls the typed handlers of one event type; one compiled instance per type, no per-call reflection.</summary>
    private abstract class HandlerInvoker
    {
        private static readonly ConcurrentDictionary<Type, HandlerInvoker> Cache = new();

        public static HandlerInvoker For(Type eventType) =>
            Cache.GetOrAdd(eventType, static type => (HandlerInvoker)Activator.CreateInstance(typeof(HandlerInvoker<>).MakeGenericType(type))!);

        public abstract Task InvokeAsync(IServiceProvider services, object domainEvent, OutboxEventContext context, CancellationToken cancellationToken);
    }

    private sealed class HandlerInvoker<TEvent> : HandlerInvoker
        where TEvent : IDomainEvent
    {
        public override async Task InvokeAsync(IServiceProvider services, object domainEvent, OutboxEventContext context, CancellationToken cancellationToken)
        {
            foreach (var handler in services.GetServices<IOutboxEventHandler<TEvent>>())
            {
                await handler.HandleAsync((TEvent)domainEvent, context, cancellationToken);
            }
        }
    }
}
