using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Poshteh.Core.Domain;

namespace Poshteh.Core.ApplicationService.Events;

public interface IEventBus
{
    Task PublishAsync<TEvent>(TEvent @event, CancellationToken cancellationToken = default)
        where TEvent : IDomainEvent;

    Task PublishAsync(object @event, CancellationToken cancellationToken = default);
}

public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent @event, CancellationToken cancellationToken = default);
}

public sealed class InMemoryEventBus(IServiceProvider serviceProvider) : IEventBus
{
    private static readonly ConcurrentDictionary<Type, Func<InMemoryEventBus, object, CancellationToken, Task>> Publishers = new();
    private static readonly MethodInfo GenericPublishMethod = typeof(InMemoryEventBus)
        .GetMethods(BindingFlags.Public | BindingFlags.Instance)
        .Single(method => method.Name == nameof(PublishAsync)
            && method.IsGenericMethodDefinition
            && method.GetParameters().Length == 2);

    public async Task PublishAsync<TEvent>(TEvent @event, CancellationToken cancellationToken = default)
        where TEvent : IDomainEvent
    {
        if (@event is null)
        {
            return;
        }

        var handlers = serviceProvider.GetServices<IDomainEventHandler<TEvent>>();
        foreach (var handler in handlers)
        {
            await handler.HandleAsync(@event, cancellationToken);
        }
    }

    public async Task PublishAsync(object @event, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(@event);

        var publisher = Publishers.GetOrAdd(@event.GetType(), static eventType => CreatePublisher(eventType));
        await publisher(this, @event, cancellationToken).ConfigureAwait(false);
    }

    private static Func<InMemoryEventBus, object, CancellationToken, Task> CreatePublisher(Type eventType)
    {
        var eventBus = Expression.Parameter(typeof(InMemoryEventBus), "eventBus");
        var domainEvent = Expression.Parameter(typeof(object), "domainEvent");
        var cancellationToken = Expression.Parameter(typeof(CancellationToken), "cancellationToken");
        var call = Expression.Call(
            eventBus,
            GenericPublishMethod.MakeGenericMethod(eventType),
            Expression.Convert(domainEvent, eventType),
            cancellationToken);

        return Expression.Lambda<Func<InMemoryEventBus, object, CancellationToken, Task>>(
            call,
            eventBus,
            domainEvent,
            cancellationToken).Compile();
    }
}
