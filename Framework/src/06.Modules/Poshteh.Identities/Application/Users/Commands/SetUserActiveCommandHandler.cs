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

/// <summary>
/// Deactivation removes every permission immediately (cache invalidated in the same commit) and changes the
/// security stamp; deactivating the last active administrator is rejected.
/// </summary>
internal sealed class SetUserActiveCommandHandler(
    IdentitiesWriteScope scope,
    UserManager<User> userManager,
    IdentitiesAccessGuard guard) : ICommandHandler<SetUserActiveCommand, Unit>
{
    public async Task<Result<Unit>> Handle(SetUserActiveCommand command, CancellationToken cancellationToken = default)
    {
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

            if (user.IsActive == command.IsActive)
            {
                return Result.Success();
            }

            if (!command.IsActive && await guard.IsActiveAdministratorAsync(user.Id, scope.Db, token))
            {
                var remains = await guard.EnsureAnotherAdministratorAsync(user.Id, scope.Db, token);
                if (remains.IsFailure)
                {
                    return remains;
                }
            }

            if (!command.IsActive && await guard.IsActiveDeveloperAsync(user.Id, scope.Db, token))
            {
                var remains = await guard.EnsureAnotherDeveloperAsync(user.Id, scope.Db, token);
                if (remains.IsFailure)
                {
                    return remains;
                }
            }

            user.IsActive = command.IsActive;
            var updated = await userManager.UpdateAsync(user);
            if (updated.Succeeded && !command.IsActive)
            {
                updated = await userManager.UpdateSecurityStampAsync(user);
            }

            if (!updated.Succeeded)
            {
                return Result.Failure(IdentityResultMapper.ToError(updated));
            }

            scope.MarkAccessChanged();
            if (command.IsActive)
            {
                scope.Raise(new IdentityUserActivated(user.Id));
                scope.Audit("User.Activated", command.ActorUserId, "User", user.Id);
            }
            else
            {
                scope.Raise(new IdentityUserDeactivated(user.Id));
                scope.Audit("User.Deactivated", command.ActorUserId, "User", user.Id);
            }

            return Result.Success();
        }, cancellationToken);

        return result.IsSuccess ? Result.Success(Unit.Value) : Result.Failure<Unit>(result.Error);
    }
}
