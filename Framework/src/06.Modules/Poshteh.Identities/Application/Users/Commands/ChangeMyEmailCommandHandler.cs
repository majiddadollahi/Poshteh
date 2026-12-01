using Microsoft.AspNetCore.Identity;
using Poshteh.Core.ApplicationService;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.Domain;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Domain.Users;
using Poshteh.Identities.Infrastructure.Identity;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Users.Commands;

internal sealed class ChangeMyEmailCommandHandler(IdentitiesWriteScope scope, UserManager<User> userManager)
    : ICommandHandler<ChangeMyEmailCommand, Unit>
{
    public async Task<Result<Unit>> Handle(ChangeMyEmailCommand command, CancellationToken cancellationToken = default)
    {
        var result = await scope.ExecuteAsync(async _ =>
        {
            var user = await userManager.FindByIdAsync(command.ActorUserId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (user is null)
            {
                return Result.Failure(IdentitiesErrors.UserNotFound);
            }

            if (!user.IsActive)
            {
                return Result.Failure(IdentitiesErrors.UserInactive);
            }

            if (!await userManager.CheckPasswordAsync(user, command.CurrentPassword))
            {
                return Result.Failure(IdentitiesErrors.PasswordMismatch);
            }

            // SetEmailAsync validates the user (uniqueness when RequireUniqueEmail), clears EmailConfirmed and
            // rotates the security stamp.
            var email = string.IsNullOrWhiteSpace(command.NewEmail) ? null : command.NewEmail.Trim();
            var changed = await userManager.SetEmailAsync(user, email);
            if (!changed.Succeeded)
            {
                return Result.Failure(IdentityResultMapper.ToError(changed));
            }

            scope.Audit("User.EmailChanged", user.Id, "User", user.Id);
            return Result.Success();
        }, cancellationToken);

        return result.IsSuccess ? Result.Success(Unit.Value) : Result.Failure<Unit>(result.Error);
    }
}
