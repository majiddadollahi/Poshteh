using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Poshteh.Core.Domain;

namespace Poshteh.Core.ApplicationService.Behaviors;

public sealed class ValidationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public const string MultipleErrorsCode = "Validation.Multiple";

    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ValidationBehavior<TRequest, TResponse>> _logger;

    public ValidationBehavior(IServiceProvider serviceProvider, ILogger<ValidationBehavior<TRequest, TResponse>> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task<Result<TResponse>> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken = default)
    {
        var failures = new List<Error>();

        foreach (var validator in _serviceProvider.GetServices<IValidator<TRequest>>())
        {
            var validationResult = validator.Validate(request);
            if (validationResult.IsFailure)
            {
                failures.Add(validationResult.Error);
            }
        }

        foreach (var validator in _serviceProvider.GetServices<IAsyncValidator<TRequest>>())
        {
            var validationResult = await validator.ValidateAsync(request, cancellationToken);
            if (validationResult.IsFailure)
            {
                failures.Add(validationResult.Error);
            }
        }

        if (failures.Count > 0)
        {
            _logger.LogWarning(
                "Validation failed for {RequestType} with {ErrorCount} error(s): {ErrorCodes}",
                typeof(TRequest).Name,
                failures.Count,
                string.Join(",", failures.Select(error => error.Code)));

            if (failures.Count == 1)
            {
                return Result.Failure<TResponse>(failures[0]);
            }

            return Result.Failure<TResponse>(new Error(
                MultipleErrorsCode,
                ErrorType.Validation,
                null,
                failures.Select(error => (object)error.Code).ToArray()));
        }

        return await next();
    }
}
