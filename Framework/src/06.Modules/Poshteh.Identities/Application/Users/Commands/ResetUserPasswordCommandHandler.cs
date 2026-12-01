using Microsoft.AspNetCore.Identity;
using Poshteh.Core.ApplicationService;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Security;
using Poshteh.Identities.Contracts.Events;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Domain.Users;
using Poshteh.Identities.Infrastructure.Identity;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Users.Commands;

/// <summary>Validation, hash replacement and security-stamp change happen in one transaction (not atomic in the reference).</summary>
internal sealed class ResetUserPasswordCommandHandler(
    IdentitiesWriteScope scope,
    UserManager<User> userManager,
    IdentitiesAccessGuard guard)
    : ICommandHandler<ResetUserPasswordCommand, Unit>
{
    public async Task<Result<Unit>> Handle(ResetUserPasswordCommand command, CancellationToken cancellationToken = default)
    {
        // A reset skips the current password; for one's own account that is a re-authentication bypass.
        // Users change their own password through me/change-password.
        if (command.ActorUserId == command.UserId)
        {
            return Result.Failure<Unit>(IdentitiesErrors.SelfPasswordResetForbidden);
        }

        var result = await scope.ExecuteAsync(async token =>
        {
            var user = await userManager.FindByIdAsync(command.UserId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (user is null)
            {
                return Result.Failure(IdentitiesErrors.UserNotFound);
            }

            var allowed = await guard.CanManageUserAsync(command.ActorUserId, user.Id, scope.Db, token);
            if (allowed.IsFailure)
            {
                return allowed;
            }

            // No token providers are registered (AddIdentityCore only), so validate first and then replace the
            // hash; RemovePassword/AddPassword both rotate the security stamp.
            var failures = new List<IdentityError>();
            foreach (var validator in userManager.PasswordValidators)
            {
                var validation = await validator.ValidateAsync(userManager, user, command.NewPassword);
                failures.AddRange(validation.Errors);
            }

            if (failures.Count > 0)
            {
                return Result.Failure(IdentityResultMapper.ToError(IdentityResult.Failed([.. failures])));
            }

            var reset = await userManager.RemovePasswordAsync(user);
            if (reset.Succeeded)
            {
                reset = await userManager.AddPasswordAsync(user, command.NewPassword);
            }

            if (!reset.Succeeded)
            {
                return Result.Failure(IdentityResultMapper.ToError(reset));
            }

            scope.Raise(new IdentityUserPasswordChanged(user.Id));
            scope.Audit("User.PasswordReset", command.ActorUserId, "User", user.Id);
            return Result.Success();
        }, cancellationToken);

        return result.IsSuccess ? Result.Success(Unit.Value) : Result.Failure<Unit>(result.Error);
    }
}
