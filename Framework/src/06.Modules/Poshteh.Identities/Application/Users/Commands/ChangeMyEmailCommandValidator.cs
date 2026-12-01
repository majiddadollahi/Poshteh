using Poshteh.Core.ApplicationService.Behaviors;
using Poshteh.Core.ApplicationService.Validations;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;

namespace Poshteh.Identities.Application.Users.Commands;

internal sealed class ChangeMyEmailCommandValidator : IValidator<ChangeMyEmailCommand>
{
    public Result Validate(ChangeMyEmailCommand request)
    {
        var errors = new List<ValidationError>();
        errors.Required(request.CurrentPassword, nameof(request.CurrentPassword), "Identities.Validation.CurrentPasswordRequired");
        errors.OptionalEmail(request.NewEmail, nameof(request.NewEmail));
        errors.ThrowIfIsInvalid();
        return Result.Success();
    }
}
