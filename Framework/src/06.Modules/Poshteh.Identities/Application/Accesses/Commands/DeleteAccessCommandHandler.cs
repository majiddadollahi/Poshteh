using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Security;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Accesses.Commands;

/// <summary>Deleting a contributed access is temporary: the next initializer run declares it again.</summary>
internal sealed class DeleteAccessCommandHandler(IdentitiesWriteScope scope, IdentitiesAccessGuard guard)
    : ICommandHandler<DeleteAccessCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeleteAccessCommand command, CancellationToken cancellationToken = default)
    {
        var result = await scope.ExecuteAsync(async token =>
        {
            var allowed = await guard.CanAdministerPermissionsAsync(command.ActorUserId, token);
            if (allowed.IsFailure)
            {
                return allowed;
            }

            var access = await scope.Db.Accesses.FirstOrDefaultAsync(candidate => candidate.Id == command.AccessId, token);
            if (access is null)
            {
                return Result.Failure(IdentitiesErrors.AccessNotFound);
            }

            scope.Db.Accesses.Remove(access);
            scope.MarkAccessChanged();
            scope.Audit("Access.Deleted", command.ActorUserId, "Access", access.Id, new Dictionary<string, string?> { ["Key"] = access.Key });
            return Result.Success();
        }, cancellationToken);

        return result.IsSuccess ? Result.Success(Unit.Value) : Result.Failure<Unit>(result.Error);
    }
}
