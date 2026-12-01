using Microsoft.AspNetCore.Identity;
using Poshteh.Core.ApplicationService;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.Domain;
using Poshteh.Identities.Contracts.Events;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Domain.Users;
using Poshteh.Identities.Infrastructure.Identity;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Users.Commands;

internal sealed class ChangeMyPasswordCommandHandler(IdentitiesWriteScope scope, UserManager<User> userManager)
    : ICommandHandler<ChangeMyPasswordCommand, Unit>
{
    public async Task<Result<Unit>> Handle(ChangeMyPasswordCommand command, CancellationToken cancellationToken = default)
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

            var changed = await userManager.ChangePasswordAsync(user, command.CurrentPassword, command.NewPassword);
            if (!changed.Succeeded)
            {
                return Result.Failure(IdentityResultMapper.ToError(changed));
            }

            scope.Raise(new IdentityUserPasswordChanged(user.Id));
            scope.Audit("User.PasswordChanged", user.Id, "User", user.Id);
            return Result.Success();
        }, cancellationToken);

        return result.IsSuccess ? Result.Success(Unit.Value) : Result.Failure<Unit>(result.Error);
    }
}
