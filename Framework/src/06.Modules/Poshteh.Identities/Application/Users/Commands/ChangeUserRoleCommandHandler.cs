using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Security;
using Poshteh.Identities.Contracts.Events;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Domain.Users;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Users.Commands;

internal sealed class ChangeUserRoleCommandHandler(IdentitiesWriteScope scope, IdentitiesAccessGuard guard)
    : ICommandHandler<ChangeUserRoleCommand, Unit>
{
    public async Task<Result<Unit>> Handle(ChangeUserRoleCommand command, CancellationToken cancellationToken = default)
    {
        var result = await scope.ExecuteAsync(async token =>
        {
            var userExists = await scope.Db.Users.AnyAsync(user => user.Id == command.UserId, token);
            if (!userExists)
            {
                return Result.Failure(IdentitiesErrors.UserNotFound);
            }

            var role = await scope.Db.Roles.FirstOrDefaultAsync(candidate => candidate.Id == command.RoleId, token);
            if (role is null)
            {
                return Result.Failure(IdentitiesErrors.RoleNotFound);
            }

            var allowed = await guard.CanChangeMembershipAsync(command.ActorUserId, command.UserId, role, scope.Db, token);
            if (allowed.IsFailure)
            {
                return allowed;
            }

            var link = await scope.Db.UserRoles.FirstOrDefaultAsync(
                candidate => candidate.UserId == command.UserId && candidate.RoleId == command.RoleId, token);

            if (command.Assign)
            {
                if (link is not null)
                {
                    return Result.Success();
                }

                scope.Db.UserRoles.Add(new UserRole { UserId = command.UserId, RoleId = command.RoleId });
            }
            else
            {
                if (link is null)
                {
                    return Result.Success();
                }

                if (guard.IsAdministratorRole(role))
                {
                    var remains = await guard.EnsureAnotherAdministratorAsync(command.UserId, scope.Db, token);
                    if (remains.IsFailure)
                    {
                        return remains;
                    }
                }
                else if (guard.IsDeveloperRole(role))
                {
                    var remains = await guard.EnsureAnotherDeveloperAsync(command.UserId, scope.Db, token);
                    if (remains.IsFailure)
                    {
                        return remains;
                    }
                }

                scope.Db.UserRoles.Remove(link);
            }

            scope.MarkAccessChanged();
            scope.Raise(new IdentityUserRolesChanged(command.UserId));
            scope.Audit(command.Assign ? "User.RoleAssigned" : "User.RoleRemoved", command.ActorUserId, "User", command.UserId,
                new Dictionary<string, string?> { ["RoleId"] = command.RoleId.ToString(System.Globalization.CultureInfo.InvariantCulture) });
            return Result.Success();
        }, cancellationToken);

        return result.IsSuccess ? Result.Success(Unit.Value) : Result.Failure<Unit>(result.Error);
    }
}
