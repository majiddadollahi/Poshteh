using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Security;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Domain.Features;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Features.Commands;

internal sealed class ReplaceFeatureAccessesCommandHandler(IdentitiesWriteScope scope, IdentitiesAccessGuard guard)
    : ICommandHandler<ReplaceFeatureAccessesCommand, Unit>
{
    public async Task<Result<Unit>> Handle(ReplaceFeatureAccessesCommand command, CancellationToken cancellationToken = default)
    {
        var result = await scope.ExecuteAsync(async token =>
        {
            var allowed = await guard.CanAdministerPermissionsAsync(command.ActorUserId, token);
            if (allowed.IsFailure)
            {
                return allowed;
            }

            if (!await scope.Db.Features.AnyAsync(feature => feature.Id == command.FeatureId, token))
            {
                return Result.Failure(IdentitiesErrors.FeatureNotFound);
            }

            var accessIds = (command.AccessIds ?? []).Distinct().ToArray();
            var found = await scope.Db.Accesses.CountAsync(access => accessIds.Contains(access.Id), token);
            if (found != accessIds.Length)
            {
                return Result.Failure(IdentitiesErrors.AccessNotFound);
            }

            var current = await scope.Db.FeatureAccesses.Where(link => link.FeatureId == command.FeatureId).ToListAsync(token);
            scope.Db.FeatureAccesses.RemoveRange(current.Where(link => !accessIds.Contains(link.AccessId)));
            foreach (var accessId in accessIds.Where(id => current.All(link => link.AccessId != id)))
            {
                scope.Db.FeatureAccesses.Add(new FeatureAccess { FeatureId = command.FeatureId, AccessId = accessId });
            }

            scope.MarkAccessChanged();
            scope.Audit("Feature.AccessesReplaced", command.ActorUserId, "Feature", command.FeatureId);
            return Result.Success();
        }, cancellationToken);

        return result.IsSuccess ? Result.Success(Unit.Value) : Result.Failure<Unit>(result.Error);
    }
}
