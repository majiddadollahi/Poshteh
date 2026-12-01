using Microsoft.AspNetCore.Http;
using Poshteh.Core.Domain;

namespace Poshteh.Endpoint.Api.Responses;

/// <summary>
/// The single ErrorType → HTTP status mapping used by both ProblemDetails and ApiResponse endpoints.
/// </summary>
public static class ApiErrorStatusCodes
{
    public static int Resolve(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return Resolve(error.Type);
    }

    public static int Resolve(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status422UnprocessableEntity,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.Unexpected => StatusCodes.Status500InternalServerError,
        _ => StatusCodes.Status400BadRequest
    };

    /// <summary>Compatibility entry point for callers that have not migrated from code-only errors.</summary>
    public static int Resolve(string? errorCode) => Resolve(Error.InferType(errorCode));
}
