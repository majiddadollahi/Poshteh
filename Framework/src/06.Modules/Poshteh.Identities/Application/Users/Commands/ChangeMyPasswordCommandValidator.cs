using Poshteh.Core.ApplicationService.Behaviors;
using Poshteh.Core.ApplicationService.Validations;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;

namespace Poshteh.Identities.Application.Users.Commands;

internal sealed class ChangeMyPasswordCommandValidator : IValidator<ChangeMyPasswordCommand>
{
    public Result Validate(ChangeMyPasswordCommand request)
    {
        var errors = new List<ValidationError>();
        errors.Required(request.CurrentPassword, nameof(request.CurrentPassword), "Identities.Validation.CurrentPasswordRequired");
        errors.Required(request.NewPassword, nameof(request.NewPassword), "Identities.Validation.PasswordRequired");
        errors.ThrowIfIsInvalid();
        return Result.Success();
    }
}
