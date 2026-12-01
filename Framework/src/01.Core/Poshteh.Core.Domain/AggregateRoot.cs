namespace Poshteh.Core.Domain;

public abstract class AggregateRoot : BaseEntity, IAggregateRoot
{
    private readonly List<IDomainEvent> _domainEvents = [];

    /// <summary>
    /// Optimistic-concurrency token. SQL Server generates this value as a rowversion; providers without
    /// native rowversion support receive an application-generated token from the persistence interceptor.
    /// </summary>
    public byte[]? RowVersion { get; protected internal set; }

    public IReadOnlyList<IDomainEvent> Events() =>  [.. _domainEvents];

    public void ClearDomainEvents()
    {
        _domainEvents.Clear();
    }

    protected void AddDomainEvent(IDomainEvent domainEvent)
    {
        _domainEvents.Add(domainEvent);
    }
}
