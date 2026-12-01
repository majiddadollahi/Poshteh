using Poshteh.Core.ApplicationService.Behaviors;
using Poshteh.Core.ApplicationService.Validations;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;

namespace Poshteh.Identities.Application.Roles.Commands;

internal sealed class SaveRoleCommandValidator : IValidator<SaveRoleCommand>
{
    public Result Validate(SaveRoleCommand request)
    {
        var errors = new List<ValidationError>();
        errors.Required(request.Name, nameof(request.Name), "Identities.Validation.RoleNameRequired");
        errors.MaxLength(request.Name, 256, nameof(request.Name), "Identities.Validation.RoleNameTooLong");
        errors.MaxLength(request.Description, 500, nameof(request.Description), "Identities.Validation.DescriptionTooLong");
        if (request.RoleId is { } id)
        {
            errors.Positive(id, nameof(request.RoleId));
        }

        errors.ThrowIfIsInvalid();
        return Result.Success();
    }
}
