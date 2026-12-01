namespace Poshteh.Core.Domain;

public abstract record StronglyTypedId<TValue>(TValue Value)
    where TValue : notnull, IComparable
{
    /// <summary>
    /// Prints only the value. Sealed so the compiler does not generate a <c>OrderId { Value = 5 }</c> form for every
    /// derived record, which would otherwise silently replace this one.
    /// </summary>
    public sealed override string ToString() => Value.ToString() ?? string.Empty;
}
