using Poshteh.Core.Domain;

namespace Poshteh.Core.ApplicationService.Behaviors;

/// <summary>
/// Validates an input request before its handler executes. A failed validation short-circuits
/// the pipeline and returns a Result.Failure without invoking the business logic.
/// </summary>
public interface IValidator<in TRequest>
{
    Result Validate(TRequest request);
}

/// <summary>Asynchronous validation for rules that require I/O.</summary>
public interface IAsyncValidator<in TRequest>
{
    Task<Result> ValidateAsync(TRequest request, CancellationToken cancellationToken = default);
}
