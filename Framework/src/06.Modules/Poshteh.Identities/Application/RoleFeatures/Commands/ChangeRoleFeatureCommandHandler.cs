using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Security;
using Poshteh.Identities.Contracts.Events;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Domain.Features;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.RoleFeatures.Commands;

internal sealed class ChangeRoleFeatureCommandHandler(IdentitiesWriteScope scope, IdentitiesAccessGuard guard)
    : ICommandHandler<ChangeRoleFeatureCommand, Unit>
{
    public async Task<Result<Unit>> Handle(ChangeRoleFeatureCommand command, CancellationToken cancellationToken = default)
    {
        var result = await scope.ExecuteAsync(async token =>
        {
            var role = await scope.Db.Roles.FirstOrDefaultAsync(candidate => candidate.Id == command.RoleId, token);
            if (role is null)
            {
                return Result.Failure(IdentitiesErrors.RoleNotFound);
            }

            var features = await scope.Db.Features.AsNoTracking().Select(feature => new { feature.Id, feature.ParentId, feature.Key }).ToListAsync(token);
            if (features.All(feature => feature.Id != command.FeatureId))
            {
                return Result.Failure(IdentitiesErrors.FeatureNotFound);
            }

            var targetIds = new HashSet<long> { command.FeatureId };
            if (command.IncludeDescendants)
            {
                var byParent = features.ToLookup(feature => feature.ParentId);
                var pending = new Queue<long>([command.FeatureId]);
                while (pending.TryDequeue(out var parentId))
                {
                    foreach (var child in byParent[parentId].Where(child => targetIds.Add(child.Id)))
                    {
                        pending.Enqueue(child.Id);
                    }
                }
            }

            var targetKeys = features.Where(feature => targetIds.Contains(feature.Id)).Select(feature => feature.Key).ToArray();
            var allowed = await guard.CanGrantFeaturesAsync(command.ActorUserId, role, targetKeys, token);
            if (allowed.IsFailure)
            {
                return allowed;
            }

            var existing = await scope.Db.RoleFeatures
                .Where(link => link.RoleId == role.Id && targetIds.Contains(link.FeatureId))
                .ToListAsync(token);

            if (command.Assign)
            {
                foreach (var featureId in targetIds.Where(id => existing.All(link => link.FeatureId != id)))
                {
                    scope.Db.RoleFeatures.Add(new RoleFeature { RoleId = role.Id, FeatureId = featureId });
                }
            }
            else
            {
                scope.Db.RoleFeatures.RemoveRange(existing);
            }

            scope.MarkAccessChanged();
            scope.Raise(new IdentityRoleFeaturesChanged(role.Id));
            scope.Audit(command.Assign ? "Role.FeaturesGranted" : "Role.FeaturesRevoked", command.ActorUserId, "Role", role.Id,
                new Dictionary<string, string?> { ["Features"] = string.Join(",", targetKeys) });
            return Result.Success();
        }, cancellationToken);

        return result.IsSuccess ? Result.Success(Unit.Value) : Result.Failure<Unit>(result.Error);
    }
}
