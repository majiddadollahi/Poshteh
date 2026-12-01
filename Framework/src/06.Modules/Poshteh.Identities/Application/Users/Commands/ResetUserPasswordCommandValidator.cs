using Poshteh.Core.ApplicationService.Behaviors;
using Poshteh.Core.ApplicationService.Validations;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;

namespace Poshteh.Identities.Application.Users.Commands;

internal sealed class ResetUserPasswordCommandValidator : IValidator<ResetUserPasswordCommand>
{
    public Result Validate(ResetUserPasswordCommand request)
    {
        var errors = new List<ValidationError>();
        errors.Positive(request.UserId, nameof(request.UserId));
        errors.Required(request.NewPassword, nameof(request.NewPassword), "Identities.Validation.PasswordRequired");
        errors.ThrowIfIsInvalid();
        return Result.Success();
    }
}
