namespace Poshteh.Core.Domain;

/// <summary>
/// Indicates that a persisted aggregate changed after it was loaded. Application pipelines translate
/// this infrastructure-neutral exception to <see cref="Error.ConcurrencyConflict"/>.
/// </summary>
public sealed class ConcurrencyException : Exception
{
    public ConcurrencyException(Exception innerException)
        : base("The record was modified by another process.", innerException)
    {
    }
}
