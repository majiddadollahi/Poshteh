using System.Reflection;
using Poshteh.Core.Domain;

namespace Poshteh.Infra.Data.Sql.Command.Outbox;

/// <summary>Settings of the Outbox processor (<c>AddOutboxProcessor</c>).</summary>
public sealed class OutboxOptions
{
    private readonly List<Type> _eventTypes = [];

    /// <summary>Event types the processor may deserialize: the allowlist. See <see cref="AddEventsFrom"/>.</summary>
    public IReadOnlyList<Type> EventTypes => _eventTypes;

    /// <summary>Rows claimed and delivered per round.</summary>
    public int BatchSize { get; set; } = 50;

    /// <summary>Wait between rounds when nothing was due.</summary>
    public TimeSpan PollingInterval { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// How long a claimed row stays reserved for one instance. Must exceed the time one batch takes, or a slow batch
    /// is taken over by another instance and delivered twice.
    /// </summary>
    public TimeSpan LeaseDuration { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Total delivery attempts before a failing row is dead-lettered.</summary>
    public int MaxAttempts { get; set; } = 10;

    /// <summary>Delay after the first failure; doubled after each further failure up to <see cref="MaxRetryDelay"/>.</summary>
    public TimeSpan BaseRetryDelay { get; set; } = TimeSpan.FromSeconds(10);

    public TimeSpan MaxRetryDelay { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>Processed rows older than this are deleted. Dead-lettered rows are kept.</summary>
    public TimeSpan RetentionPeriod { get; set; } = TimeSpan.FromDays(7);

    /// <summary>How often the processor deletes processed rows past <see cref="RetentionPeriod"/>.</summary>
    public TimeSpan CleanupInterval { get; set; } = TimeSpan.FromHours(1);

    /// <summary>
    /// Allows every concrete <see cref="IDomainEvent"/> type of <paramref name="assemblies"/> (normally the domain
    /// assemblies). Rows whose event name is not allowed are dead-lettered, never loaded by type name. Event types
    /// of registered <c>IOutboxEventHandler&lt;T&gt;</c>s are allowed automatically.
    /// </summary>
    public OutboxOptions AddEventsFrom(params Assembly[] assemblies)
    {
        ArgumentNullException.ThrowIfNull(assemblies);
        foreach (var type in assemblies.SelectMany(assembly => assembly.GetTypes()))
        {
            if (type is { IsClass: true, IsAbstract: false, ContainsGenericParameters: false } && typeof(IDomainEvent).IsAssignableFrom(type))
            {
                AddEvent(type);
            }
        }

        return this;
    }

    public OutboxOptions AddEvent<TEvent>() where TEvent : IDomainEvent => AddEvent(typeof(TEvent));

    public OutboxOptions AddEvent(Type eventType)
    {
        ArgumentNullException.ThrowIfNull(eventType);
        if (!typeof(IDomainEvent).IsAssignableFrom(eventType))
        {
            throw new ArgumentException($"{eventType} does not implement {nameof(IDomainEvent)}.", nameof(eventType));
        }

        if (!_eventTypes.Contains(eventType))
        {
            _eventTypes.Add(eventType);
        }

        return this;
    }

    internal List<string> Validate()
    {
        var failures = new List<string>();
        if (BatchSize < 1) failures.Add($"{nameof(BatchSize)} must be at least 1.");
        if (MaxAttempts < 1) failures.Add($"{nameof(MaxAttempts)} must be at least 1.");
        if (PollingInterval <= TimeSpan.Zero) failures.Add($"{nameof(PollingInterval)} must be positive.");
        if (LeaseDuration <= TimeSpan.Zero) failures.Add($"{nameof(LeaseDuration)} must be positive.");
        if (BaseRetryDelay < TimeSpan.Zero || MaxRetryDelay < BaseRetryDelay) failures.Add($"{nameof(BaseRetryDelay)} must be non-negative and not above {nameof(MaxRetryDelay)}.");
        if (RetentionPeriod <= TimeSpan.Zero) failures.Add($"{nameof(RetentionPeriod)} must be positive.");
        if (CleanupInterval <= TimeSpan.Zero) failures.Add($"{nameof(CleanupInterval)} must be positive.");
        return failures;
    }
}

internal sealed class OutboxOptionsValidator : Microsoft.Extensions.Options.IValidateOptions<OutboxOptions>
{
    public Microsoft.Extensions.Options.ValidateOptionsResult Validate(string? name, OutboxOptions options)
    {
        var failures = options.Validate().Select(failure => "Outbox: " + failure).ToList();
        return failures.Count == 0
            ? Microsoft.Extensions.Options.ValidateOptionsResult.Success
            : Microsoft.Extensions.Options.ValidateOptionsResult.Fail(failures);
    }
}
