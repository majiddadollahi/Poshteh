using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Security;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Features.Commands;

/// <summary>A feature with children returns a 409 instead of the reference's database exception.</summary>
internal sealed class DeleteFeatureCommandHandler(IdentitiesWriteScope scope, IdentitiesAccessGuard guard)
    : ICommandHandler<DeleteFeatureCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeleteFeatureCommand command, CancellationToken cancellationToken = default)
    {
        var result = await scope.ExecuteAsync(async token =>
        {
            var allowed = await guard.CanAdministerPermissionsAsync(command.ActorUserId, token);
            if (allowed.IsFailure)
            {
                return allowed;
            }

            var feature = await scope.Db.Features.FirstOrDefaultAsync(candidate => candidate.Id == command.FeatureId, token);
            if (feature is null)
            {
                return Result.Failure(IdentitiesErrors.FeatureNotFound);
            }

            if (await scope.Db.Features.AnyAsync(candidate => candidate.ParentId == feature.Id, token))
            {
                return Result.Failure(IdentitiesErrors.FeatureHasChildren);
            }

            scope.Db.Features.Remove(feature);
            scope.MarkAccessChanged();
            scope.Audit("Feature.Deleted", command.ActorUserId, "Feature", feature.Id, new Dictionary<string, string?> { ["Key"] = feature.Key });
            return Result.Success();
        }, cancellationToken);

        return result.IsSuccess ? Result.Success(Unit.Value) : Result.Failure<Unit>(result.Error);
    }
}
