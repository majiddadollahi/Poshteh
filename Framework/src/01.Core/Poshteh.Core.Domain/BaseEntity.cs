namespace Poshteh.Core.Domain;

/// <summary>
/// Base type for a business object whose identity persists across state changes.
/// <c>Id</c> is a database-generated identity column: it stays 0 until the entity is
/// persisted, at which point the persistence adapter assigns it through the protected setter.
/// Because of that, two transient (unsaved) entities are never considered equal, even if
/// both currently have <c>Id == 0</c> — only entities that have been assigned a real id
/// can be compared by identity.
/// </summary>
public abstract class BaseEntity : IEquatable<BaseEntity>
{
    protected BaseEntity()
    {
    }

    public long Id { get; protected set; }

    public DateTime? CreatedDate { get; protected internal set; }
    public string? CreatedBy { get; protected internal set; }
    public DateTime? UpdateDate { get; protected internal set; }
    public string? ModifiedBy { get; protected internal set; }

    public bool Equals(BaseEntity? other)
    {
        if (other is null)
        {
            return false;
        }

        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (GetType() != other.GetType())
        {
            return false;
        }

        return Id != 0 && other.Id != 0 && Id == other.Id;
    }

    public override bool Equals(object? obj) => Equals(obj as BaseEntity);

    /// <summary>
    /// Uses the entity type as a stable hash for the whole lifetime of the instance. This deliberately
    /// trades hash distribution for correctness: a database-generated <see cref="Id"/> may change from
    /// zero to a value after an entity has already been inserted into a hash-based collection.
    /// </summary>
    public override int GetHashCode() => GetType().GetHashCode();

    public static bool operator ==(BaseEntity? left, BaseEntity? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(BaseEntity? left, BaseEntity? right) => !(left == right);
}
