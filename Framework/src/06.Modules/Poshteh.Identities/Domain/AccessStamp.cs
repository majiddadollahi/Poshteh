namespace Poshteh.Identities.Domain;

/// <summary>
/// Single-row counter bumped inside every transaction that changes who can access what. Each instance polls it
/// to invalidate its in-memory permission cache, which makes invalidation work across instances.
/// </summary>
internal sealed class AccessStamp
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;

    public long Version { get; set; }
}
