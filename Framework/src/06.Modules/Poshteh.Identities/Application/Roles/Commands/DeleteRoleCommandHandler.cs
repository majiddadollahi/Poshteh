using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Security;
using Poshteh.Identities.Contracts.Events;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Roles.Commands;

/// <summary>System roles cannot be deleted. Deleting a role removes its memberships and feature links.</summary>
internal sealed class DeleteRoleCommandHandler(IdentitiesWriteScope scope, IdentitiesAccessGuard guard)
    : ICommandHandler<DeleteRoleCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeleteRoleCommand command, CancellationToken cancellationToken = default)
    {
        var result = await scope.ExecuteAsync(async token =>
        {
            var role = await scope.Db.Roles.FirstOrDefaultAsync(candidate => candidate.Id == command.RoleId, token);
            if (role is null)
            {
                return Result.Failure(IdentitiesErrors.RoleNotFound);
            }

            if (role.IsSystemRole || guard.IsAdministratorRole(role))
            {
                return Result.Failure(IdentitiesErrors.SystemRoleProtected);
            }

            var memberIds = await scope.Db.UserRoles.Where(link => link.RoleId == role.Id).Select(link => link.UserId).ToListAsync(token);
            scope.Db.Roles.Remove(role);

            scope.MarkAccessChanged();
            foreach (var userId in memberIds)
            {
                scope.Raise(new IdentityUserRolesChanged(userId));
            }

            scope.Audit("Role.Deleted", command.ActorUserId, "Role", role.Id);
            return Result.Success();
        }, cancellationToken);

        return result.IsSuccess ? Result.Success(Unit.Value) : Result.Failure<Unit>(result.Error);
    }
}
