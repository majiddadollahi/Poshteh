using Poshteh.Core.ApplicationService.Behaviors;
using Poshteh.Core.ApplicationService.Validations;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Contracts.Extensibility;

namespace Poshteh.Identities.Application.Accesses.Commands;

internal sealed class SaveAccessCommandValidator : IValidator<SaveAccessCommand>
{
    private static readonly HashSet<string> HttpMethods = new(StringComparer.OrdinalIgnoreCase) { "GET", "POST", "PUT", "PATCH", "DELETE", "HEAD", "OPTIONS" };

    public Result Validate(SaveAccessCommand request)
    {
        var errors = new List<ValidationError>();
        if (request.AccessId is null)
        {
            errors.Required(request.Key, nameof(request.Key), "Identities.Validation.AccessKeyRequired");
            errors.MaxLength(request.Key, 200, nameof(request.Key), "Identities.Validation.KeyTooLong");
        }

        errors.Required(request.Title, nameof(request.Title), "Identities.Validation.TitleRequired");
        errors.MaxLength(request.Title, 200, nameof(request.Title), "Identities.Validation.TitleTooLong");
        if (string.IsNullOrWhiteSpace(request.HttpMethod) || !HttpMethods.Contains(request.HttpMethod.Trim()))
        {
            errors.Add(new ValidationError(nameof(request.HttpMethod), "Identities.Validation.HttpMethodInvalid"));
        }

        errors.Required(request.RoutePattern, nameof(request.RoutePattern), "Identities.Validation.RoutePatternRequired");
        errors.MaxLength(request.RoutePattern, 400, nameof(request.RoutePattern), "Identities.Validation.RoutePatternTooLong");
        if (!Enum.IsDefined(request.Mode))
        {
            errors.Add(new ValidationError(nameof(request.Mode), "Identities.Validation.AccessModeInvalid"));
        }

        errors.ThrowIfIsInvalid();
        return Result.Success();
    }
}
