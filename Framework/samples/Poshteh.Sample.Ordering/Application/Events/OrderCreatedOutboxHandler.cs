using Microsoft.Extensions.Logging;
using Poshteh.Core.Contract.Outbox;
using Poshteh.Sample.Ordering.Domain.Events;

namespace Poshteh.Sample.Ordering.Application.Events;

/// <summary>
/// Same event, delivered by the background Outbox processor a moment after commit (and again after a crash, so a
/// real handler would use <see cref="OutboxEventContext.EventId"/> to ignore repeats). Use this kind of handler
/// for reactions that must not be lost, such as notifying another service.
/// </summary>
public sealed partial class OrderCreatedOutboxHandler(ILogger<OrderCreatedOutboxHandler> logger) : IOutboxEventHandler<OrderCreatedEvent>
{
    public Task HandleAsync(OrderCreatedEvent @event, OutboxEventContext context, CancellationToken cancellationToken = default)
    {
        LogDelivered(context.EventId, context.Attempt, @event.CustomerName);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Outbox delivered OrderCreated {EventId} (attempt {Attempt}) for {CustomerName}")]
    private partial void LogDelivered(Guid eventId, int attempt, string customerName);
}
