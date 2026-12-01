using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Application.Security;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Domain.Features;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Features.Commands;

internal sealed class SaveFeatureCommandHandler(IdentitiesWriteScope scope, IdentitiesAccessGuard guard)
    : ICommandHandler<SaveFeatureCommand, FeatureDto>
{
    public async Task<Result<FeatureDto>> Handle(SaveFeatureCommand command, CancellationToken cancellationToken = default)
    {
        Feature? saved = null;
        var result = await scope.ExecuteAsync(async token =>
        {
            var allowed = await guard.CanAdministerPermissionsAsync(command.ActorUserId, token);
            if (allowed.IsFailure)
            {
                return allowed;
            }

            Feature feature;
            if (command.FeatureId is { } featureId)
            {
                var existing = await scope.Db.Features.FirstOrDefaultAsync(candidate => candidate.Id == featureId, token);
                if (existing is null)
                {
                    return Result.Failure(IdentitiesErrors.FeatureNotFound);
                }

                feature = existing;
            }
            else
            {
                var key = command.Key!.Trim();
                if (await scope.Db.Features.AnyAsync(candidate => candidate.Key == key, token))
                {
                    return Result.Failure(IdentitiesErrors.FeatureAlreadyExists);
                }

                feature = new Feature { Key = key };
                scope.Db.Features.Add(feature);
            }

            if (command.ParentId is { } parentId)
            {
                var parentCheck = await ValidateParentAsync(feature.Id, parentId, token);
                if (parentCheck.IsFailure)
                {
                    return parentCheck;
                }
            }

            var accessAffecting = feature.Id == 0 || feature.IsEnabled != command.IsEnabled;
            feature.Title = command.Title.Trim();
            feature.ParentId = command.ParentId;
            feature.IsEnabled = command.IsEnabled;
            feature.IsDependent = command.IsDependent;
            feature.SortOrder = command.SortOrder;
            await scope.Db.SaveChangesAsync(token);

            if (accessAffecting)
            {
                scope.MarkAccessChanged();
            }

            scope.Audit(command.FeatureId is null ? "Feature.Created" : "Feature.Updated", command.ActorUserId, "Feature", feature.Id);
            saved = feature;
            return Result.Success();
        }, cancellationToken);

        return result.IsSuccess ? Result.Success(IdentitiesReadModels.ToDto(saved!)) : Result.Failure<FeatureDto>(result.Error);
    }

    /// <summary>The parent must exist and must not be the feature itself or one of its descendants.</summary>
    private async Task<Result> ValidateParentAsync(long featureId, long parentId, CancellationToken cancellationToken)
    {
        var parents = await scope.Db.Features.AsNoTracking()
            .Select(feature => new { feature.Id, feature.ParentId })
            .ToDictionaryAsync(feature => feature.Id, feature => feature.ParentId, cancellationToken);

        if (!parents.ContainsKey(parentId))
        {
            return Result.Failure(IdentitiesErrors.ParentFeatureNotFound);
        }

        if (featureId == 0)
        {
            return Result.Success();
        }

        long? current = parentId;
        var visited = new HashSet<long>();
        while (current is { } id && visited.Add(id))
        {
            if (id == featureId)
            {
                return Result.Failure(IdentitiesErrors.FeatureCircularParent);
            }

            current = parents.GetValueOrDefault(id);
        }

        return Result.Success();
    }
}
