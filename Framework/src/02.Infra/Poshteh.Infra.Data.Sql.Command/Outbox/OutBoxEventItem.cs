namespace Poshteh.Infra.Data.Sql.Command.Outbox;

/// <summary>
/// A row written in the same transaction as the aggregate change that raised it
/// (the Transactional Outbox pattern), delivered later by <see cref="OutboxProcessor"/>.
/// </summary>
public class OutBoxEventItem
{
    public Guid EventId { get; set; }
    public string OccurredByUserId { get; set; } = string.Empty;
    public DateTime OccurredOn { get; set; }
    public string AggregateId { get; set; } = string.Empty;
    public string AggregateName { get; set; } = string.Empty;
    public string AggregateTypeName { get; set; } = string.Empty;
    public string EventName { get; set; } = string.Empty;

    /// <summary>
    /// Logical event name (<c>DomainEventNameAttribute</c> or the type's full name without assembly). Resolved
    /// only through the allowlist of <see cref="OutboxEventTypeRegistry"/>; never loaded with <c>Type.GetType</c>.
    /// </summary>
    public string EventTypeName { get; set; } = string.Empty;

    public string EventPayload { get; set; } = string.Empty;
    public string TraceId { get; set; } = string.Empty;
    public string SpanId { get; set; } = string.Empty;

    public OutboxEventStatus Status { get; set; }

    /// <summary>Earliest time (UTC) of the next delivery attempt; moves forward with each failure (backoff).</summary>
    public DateTime NextAttemptOn { get; set; }

    /// <summary>Lease owner: set while one processor instance delivers the row.</summary>
    public Guid? LockId { get; set; }

    /// <summary>Lease end (UTC). After it another instance may take the row over.</summary>
    public DateTime? LockedUntil { get; set; }

    public DateTime? ProcessedOn { get; set; }

    /// <summary>Failed delivery attempts so far.</summary>
    public int RetryCount { get; set; }

    public string? LastError { get; set; }
}

public enum OutboxEventStatus
{
    /// <summary>Waiting for (another) delivery attempt.</summary>
    Pending = 0,

    /// <summary>Every handler succeeded (or the event has no Outbox handler). Removed after the retention period.</summary>
    Processed = 1,

    /// <summary>Gave up: too many failures, an unregistered event name or an unreadable payload. Kept for inspection.</summary>
    DeadLettered = 2
}
