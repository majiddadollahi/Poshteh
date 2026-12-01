using Poshteh.Core.Domain;

namespace Poshteh.Core.Contract.Outbox;

/// <summary>
/// Handles a domain event read back from the transactional Outbox by the background processor, after the
/// transaction that raised it committed. Delivery is <b>at least once</b>: a crash between the handler and the
/// acknowledgement, an expired lease or a retry after another handler of the same event failed delivers it again,
/// so use <see cref="OutboxEventContext.EventId"/> as the idempotency key.
/// <para>
/// Independent of <c>IDomainEventHandler&lt;T&gt;</c> (in-process, best-effort, right after commit): an event goes to
/// each kind of handler once, so implement exactly one of them for a given reaction.
/// </para>
/// </summary>
public interface IOutboxEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent @event, OutboxEventContext context, CancellationToken cancellationToken = default);
}

/// <summary>Metadata of the Outbox row being delivered.</summary>
/// <param name="EventId">Unique, stable id of the stored event: the idempotency key.</param>
/// <param name="EventName">Logical event name (see <see cref="DomainEventNameAttribute"/>).</param>
/// <param name="OccurredOn">When the event was raised (UTC), as stored in the row.</param>
/// <param name="Attempt">1 for the first delivery, then 2, 3, … on retries.</param>
/// <param name="TraceId">Trace id of the request that raised the event, when one was active.</param>
public sealed record OutboxEventContext(Guid EventId, string EventName, DateTime OccurredOn, int Attempt, string? TraceId);

/// <summary>Untyped handler that was never invoked by the framework.</summary>
[Obsolete("Never invoked by the framework. Implement IOutboxEventHandler<TEvent> instead; it will be removed in a later version.")]
public interface IOutboxEventHandler
{
    string EventTypeName { get; }

    Task HandleAsync(string eventPayload, CancellationToken cancellationToken = default);
}
