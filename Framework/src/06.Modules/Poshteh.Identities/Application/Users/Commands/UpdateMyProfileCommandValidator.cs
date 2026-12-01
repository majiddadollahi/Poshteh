using Poshteh.Core.ApplicationService.Behaviors;
using Poshteh.Core.ApplicationService.Validations;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;

namespace Poshteh.Identities.Application.Users.Commands;

internal sealed class UpdateMyProfileCommandValidator : IValidator<UpdateMyProfileCommand>
{
    public Result Validate(UpdateMyProfileCommand request)
    {
        var errors = new List<ValidationError>();
        errors.Required(request.FirstName, nameof(request.FirstName), "Identities.Validation.FirstNameRequired");
        errors.MaxLength(request.FirstName, 100, nameof(request.FirstName), "Identities.Validation.FirstNameTooLong");
        errors.Required(request.LastName, nameof(request.LastName), "Identities.Validation.LastNameRequired");
        errors.MaxLength(request.LastName, 100, nameof(request.LastName), "Identities.Validation.LastNameTooLong");
        errors.MaxLength(request.ProfilePictureUrl, 500, nameof(request.ProfilePictureUrl), "Identities.Validation.ProfilePictureUrlTooLong");
        errors.OptionalHttpsUrl(request.ProfilePictureUrl, nameof(request.ProfilePictureUrl), "Identities.Validation.ProfilePictureUrlInvalid");
        errors.ThrowIfIsInvalid();
        return Result.Success();
    }
}
