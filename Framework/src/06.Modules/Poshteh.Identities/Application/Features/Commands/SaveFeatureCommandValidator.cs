using Poshteh.Core.ApplicationService.Behaviors;
using Poshteh.Core.ApplicationService.Validations;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;

namespace Poshteh.Identities.Application.Features.Commands;

internal sealed class SaveFeatureCommandValidator : IValidator<SaveFeatureCommand>
{
    public Result Validate(SaveFeatureCommand request)
    {
        var errors = new List<ValidationError>();
        if (request.FeatureId is null)
        {
            errors.Required(request.Key, nameof(request.Key), "Identities.Validation.FeatureKeyRequired");
            errors.MaxLength(request.Key, 200, nameof(request.Key), "Identities.Validation.KeyTooLong");
        }

        errors.Required(request.Title, nameof(request.Title), "Identities.Validation.TitleRequired");
        errors.MaxLength(request.Title, 200, nameof(request.Title), "Identities.Validation.TitleTooLong");
        errors.ThrowIfIsInvalid();
        return Result.Success();
    }
}
