using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Poshteh.Core.Contract.Outbox;
using Poshteh.Core.Domain;
using Poshteh.Infra.Data.Sql.Command.DBContexts;

namespace Poshteh.Infra.Data.Sql.Tests;

public sealed class Widget : AggregateRoot
{
    private Widget()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public static Widget Create(string name)
    {
        var widget = new Widget { Name = name };
        widget.AddDomainEvent(new WidgetCreated(name));
        return widget;
    }
}

[DomainEventName("Tests.WidgetCreated")]
public sealed class WidgetCreated(string name) : DomainEvent
{
    public string Name { get; } = name;
}

/// <summary>A domain event that no host allows (not in the allowlist, no handler).</summary>
public sealed class SecretEvent : DomainEvent;

public sealed class TestDbContext(DbContextOptions<TestDbContext> options) : BaseCommandDbContext(options)
{
    public DbSet<Widget> Widgets => Set<Widget>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Widget>(widget =>
        {
            widget.ToTable("Widgets");
            widget.HasKey(entity => entity.Id);
            widget.Property(entity => entity.Name).HasMaxLength(100);
        });
    }
}

/// <summary>Shared across hosts of one test (singleton instance passed in), so restarts and instances add up.</summary>
public sealed class DeliveryLog
{
    private int _failuresRemaining;

    public ConcurrentDictionary<Guid, int> CountByEventId { get; } = new();

    public ConcurrentQueue<(WidgetCreated Event, OutboxEventContext Context)> Deliveries { get; } = new();

    public int FailuresRemaining
    {
        get => Volatile.Read(ref _failuresRemaining);
        set => Volatile.Write(ref _failuresRemaining, value);
    }

    public bool TryConsumeFailure()
    {
        while (true)
        {
            var current = Volatile.Read(ref _failuresRemaining);
            if (current <= 0)
            {
                return false;
            }

            if (Interlocked.CompareExchange(ref _failuresRemaining, current - 1, current) == current)
            {
                return true;
            }
        }
    }
}

public sealed class RecordingWidgetHandler(DeliveryLog log) : IOutboxEventHandler<WidgetCreated>
{
    public Task HandleAsync(WidgetCreated @event, OutboxEventContext context, CancellationToken cancellationToken = default)
    {
        if (log.TryConsumeFailure())
        {
            throw new InvalidOperationException("Simulated handler failure.");
        }

        log.CountByEventId.AddOrUpdate(context.EventId, 1, (_, count) => count + 1);
        log.Deliveries.Enqueue((@event, context));
        return Task.CompletedTask;
    }
}

public sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}
