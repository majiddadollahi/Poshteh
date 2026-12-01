namespace Poshteh.Core.Domain;

/// <summary>
/// Domain/application error identified by a stable code and a human-readable reason.
/// Localized text can still be resolved at the API boundary via an application-localizer,
/// but the root cause is never hidden; it is carried explicitly as a first-class value.
/// </summary>
public sealed class Error : IEquatable<Error>
{
    private static readonly object[] EmptyArgs = Array.Empty<object>();

    public static readonly Error None = new(string.Empty, ErrorType.Failure, "No error");
    public static readonly Error NullValue = new("Error.NullValue", ErrorType.Validation, "A null value was supplied where a valid value was required.");
    public static readonly Error ConcurrencyConflict = new("Error.ConcurrencyConflict", ErrorType.Conflict, "The record was modified by another process. Please reload and try again.");

    public string Code { get; }
    public string Message { get; }
    public object[] Args { get; }
    public ErrorType Type { get; }

    public Error(string code, string? message = null, params object[] args)
        : this(code, InferType(code), message, args)
    {
    }

    public Error(string code, ErrorType type, string? message = null, params object[] args)
    {
        Code = code ?? string.Empty;
        Message = string.IsNullOrWhiteSpace(message) ? code ?? string.Empty : message;
        Args = args is { Length: > 0 } ? args : EmptyArgs;
        Type = type;
    }

    /// <summary>
    /// Creates an error that carries only format arguments (no explicit message). Prefer this over
    /// <c>new Error(code, arg)</c>, which would silently bind the first argument to <see cref="Message"/>.
    /// </summary>
    public static Error WithArgs(string code, params object[] args) => new(code, null, args);

    /// <summary>
    /// Compatibility inference for existing error codes. New errors should pass <see cref="ErrorType"/>
    /// explicitly so changing a code never changes transport behavior.
    /// </summary>
    public static ErrorType InferType(string? code)
    {
        var value = code ?? string.Empty;

        if (value.Contains("NotFound", StringComparison.OrdinalIgnoreCase))
        {
            return ErrorType.NotFound;
        }

        if (value.Contains("Unauthorized", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("InvalidCredentials", StringComparison.OrdinalIgnoreCase))
        {
            return ErrorType.Unauthorized;
        }

        if (value.Contains("Forbidden", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("AccessDenied", StringComparison.OrdinalIgnoreCase))
        {
            return ErrorType.Forbidden;
        }

        if (value.Contains("Conflict", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("AlreadyExists", StringComparison.OrdinalIgnoreCase))
        {
            return ErrorType.Conflict;
        }

        if (value.Contains("Validation", StringComparison.OrdinalIgnoreCase))
        {
            return ErrorType.Validation;
        }

        if (value.Contains("Unexpected", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("Unhandled", StringComparison.OrdinalIgnoreCase))
        {
            return ErrorType.Unexpected;
        }

        return ErrorType.Failure;
    }

    public bool Equals(Error? other) =>
        other is not null && string.Equals(Code, other.Code, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is Error other && Equals(other);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Code);

    public static bool operator ==(Error? left, Error? right) => Equals(left, right);

    public static bool operator !=(Error? left, Error? right) => !Equals(left, right);

    public override string ToString() =>
        Args.Length == 0 ? Message : string.Format(Message, Args);
}
