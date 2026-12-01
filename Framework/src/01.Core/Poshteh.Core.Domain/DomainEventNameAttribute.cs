namespace Poshteh.Core.Domain;

/// <summary>
/// Stable logical name of a domain event, stored with the event (e.g. in the Outbox) instead of its CLR type name.
/// Set it before the first release of an event so the type can later be renamed or moved without breaking rows
/// that are already stored. Without it, the type's full name (namespace + name, no assembly) is used.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class DomainEventNameAttribute(string name) : Attribute
{
    public string Name { get; } = string.IsNullOrWhiteSpace(name)
        ? throw new ArgumentException("A domain event name must not be empty.", nameof(name))
        : name.Trim();
}
