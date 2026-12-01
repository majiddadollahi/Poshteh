using System.Reflection;
using Poshteh.Core.Domain;

namespace Poshteh.Infra.Data.Sql.Command.Outbox;

/// <summary>
/// Allowlist that maps stored event names to CLR types. The processor never calls <c>Type.GetType</c> on data read
/// from the database, so a tampered or stale row cannot make it load or instantiate an arbitrary type.
/// </summary>
public sealed class OutboxEventTypeRegistry
{
    private readonly Dictionary<string, Type> _types = new(StringComparer.Ordinal);

    public OutboxEventTypeRegistry(IEnumerable<Type> eventTypes)
    {
        ArgumentNullException.ThrowIfNull(eventTypes);
        foreach (var type in eventTypes.Distinct())
        {
            var name = NameOf(type);
            if (_types.TryGetValue(name, out var existing) && existing != type)
            {
                throw new InvalidOperationException(
                    $"Outbox event name '{name}' is used by both {existing} and {type}. Give one of them a distinct [{nameof(DomainEventNameAttribute)}].");
            }

            _types[name] = type;
        }
    }

    public IReadOnlyCollection<string> Names => _types.Keys;

    public bool TryResolve(string name, out Type type) => _types.TryGetValue(name, out type!);

    /// <summary>The name stored for <paramref name="eventType"/>: its <see cref="DomainEventNameAttribute"/> or full name.</summary>
    public static string NameOf(Type eventType)
    {
        ArgumentNullException.ThrowIfNull(eventType);
        return eventType.GetCustomAttribute<DomainEventNameAttribute>()?.Name ?? eventType.FullName ?? eventType.Name;
    }
}
