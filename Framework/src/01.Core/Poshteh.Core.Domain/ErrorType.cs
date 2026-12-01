namespace Poshteh.Core.Domain;

/// <summary>
/// Semantic category of an error. HTTP and other transports map this category instead of parsing
/// application-specific error codes.
/// </summary>
public enum ErrorType : byte
{
    Failure = 0,
    Validation = 1,
    NotFound = 2,
    Conflict = 3,
    Unauthorized = 4,
    Forbidden = 5,
    Unexpected = 6
}
