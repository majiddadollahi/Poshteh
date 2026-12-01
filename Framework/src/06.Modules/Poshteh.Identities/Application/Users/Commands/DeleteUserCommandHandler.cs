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

internal sealed class DeleteUserCommandHandler(
    IdentitiesWriteScope scope,
    UserManager<User> userManager,
    IdentitiesAccessGuard guard) : ICommandHandler<DeleteUserCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeleteUserCommand command, CancellationToken cancellationToken = default)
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

            if (await guard.IsActiveAdministratorAsync(user.Id, scope.Db, token))
            {
                var remains = await guard.EnsureAnotherAdministratorAsync(user.Id, scope.Db, token);
                if (remains.IsFailure)
                {
                    return remains;
                }
            }

            if (await guard.IsActiveDeveloperAsync(user.Id, scope.Db, token))
            {
                var remains = await guard.EnsureAnotherDeveloperAsync(user.Id, scope.Db, token);
                if (remains.IsFailure)
                {
                    return remains;
                }
            }

            var deleted = await userManager.DeleteAsync(user);
            if (!deleted.Succeeded)
            {
                return Result.Failure(IdentityResultMapper.ToError(deleted));
            }

            scope.MarkAccessChanged();
            scope.Raise(new IdentityUserDeleted(user.Id));
            scope.Audit("User.Deleted", command.ActorUserId, "User", user.Id);
            return Result.Success();
        }, cancellationToken);

        return result.IsSuccess ? Result.Success(Unit.Value) : Result.Failure<Unit>(result.Error);
    }
}
