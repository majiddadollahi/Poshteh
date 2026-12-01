using Poshteh.Core.ApplicationService.Behaviors;
using Poshteh.Core.ApplicationService.Validations;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;

namespace Poshteh.Identities.Application.Initial.Commands;

internal sealed class InitializeIdentitiesCommandValidator : IValidator<InitializeIdentitiesCommand>
{
    public Result Validate(InitializeIdentitiesCommand request)
    {
        var errors = new List<ValidationError>();
        errors.Required(request.SetupKey, nameof(request.SetupKey), "Identities.Validation.SetupKeyRequired");
        errors.Required(request.UserName, nameof(request.UserName), "Identities.Validation.UserNameRequired");
        errors.MaxLength(request.UserName, 256, nameof(request.UserName), "Identities.Validation.UserNameTooLong");
        errors.Required(request.Password, nameof(request.Password), "Identities.Validation.PasswordRequired");
        errors.Required(request.FirstName, nameof(request.FirstName), "Identities.Validation.FirstNameRequired");
        errors.MaxLength(request.FirstName, 100, nameof(request.FirstName), "Identities.Validation.FirstNameTooLong");
        errors.Required(request.LastName, nameof(request.LastName), "Identities.Validation.LastNameRequired");
        errors.MaxLength(request.LastName, 100, nameof(request.LastName), "Identities.Validation.LastNameTooLong");
        errors.OptionalEmail(request.Email, nameof(request.Email));
        errors.ThrowIfIsInvalid();
        return Result.Success();
    }
}
