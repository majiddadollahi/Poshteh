using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Security;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Roles.Commands;

/// <summary>An inactive role grants nothing (a reference defect). The administrator role can never be deactivated.</summary>
internal sealed class SetRoleActiveCommandHandler(IdentitiesWriteScope scope, IdentitiesAccessGuard guard)
    : ICommandHandler<SetRoleActiveCommand, Unit>
{
    public async Task<Result<Unit>> Handle(SetRoleActiveCommand command, CancellationToken cancellationToken = default)
    {
        var result = await scope.ExecuteAsync(async token =>
        {
            var role = await scope.Db.Roles.FirstOrDefaultAsync(candidate => candidate.Id == command.RoleId, token);
            if (role is null)
            {
                return Result.Failure(IdentitiesErrors.RoleNotFound);
            }

            if (role.IsActive == command.IsActive)
            {
                return Result.Success();
            }

            if (!command.IsActive && guard.IsAdministratorRole(role))
            {
                return Result.Failure(IdentitiesErrors.LastAdministrator);
            }

            if (!command.IsActive && guard.IsDeveloperRole(role))
            {
                return Result.Failure(IdentitiesErrors.LastDeveloper);
            }

            var allowed = await guard.CanManageRoleAsync(command.ActorUserId, role, token);
            if (allowed.IsFailure)
            {
                return allowed;
            }

            role.IsActive = command.IsActive;
            role.ConcurrencyStamp = Guid.NewGuid().ToString();
            scope.MarkAccessChanged();
            scope.Audit(command.IsActive ? "Role.Activated" : "Role.Deactivated", command.ActorUserId, "Role", role.Id);
            return Result.Success();
        }, cancellationToken);

        return result.IsSuccess ? Result.Success(Unit.Value) : Result.Failure<Unit>(result.Error);
    }
}
