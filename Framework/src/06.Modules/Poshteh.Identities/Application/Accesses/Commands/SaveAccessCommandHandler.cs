using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Application.Security;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Domain.Accesses;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Accesses.Commands;

internal sealed class SaveAccessCommandHandler(IdentitiesWriteScope scope, IdentitiesAccessGuard guard)
    : ICommandHandler<SaveAccessCommand, AccessDto>
{
    public async Task<Result<AccessDto>> Handle(SaveAccessCommand command, CancellationToken cancellationToken = default)
    {
        var saved = await scope.ExecuteAsync(async token =>
        {
            var allowed = await guard.CanAdministerPermissionsAsync(command.ActorUserId, token);
            if (allowed.IsFailure)
            {
                return Result.Failure<long>(allowed.Error);
            }

            Access access;
            if (command.AccessId is { } accessId)
            {
                var existing = await scope.Db.Accesses.FirstOrDefaultAsync(candidate => candidate.Id == accessId, token);
                if (existing is null)
                {
                    return Result.Failure<long>(IdentitiesErrors.AccessNotFound);
                }

                access = existing;
            }
            else
            {
                var key = command.Key!.Trim();
                if (await scope.Db.Accesses.AnyAsync(candidate => candidate.Key == key, token))
                {
                    return Result.Failure<long>(IdentitiesErrors.AccessAlreadyExists);
                }

                access = new Access { Key = key, CreatedAt = scope.UtcNow };
                scope.Db.Accesses.Add(access);
            }

            access.Title = command.Title.Trim();
            access.HttpMethod = command.HttpMethod.Trim().ToUpperInvariant();
            access.RoutePattern = command.RoutePattern.Trim().Trim('/');
            access.Mode = command.Mode;
            access.IsEnabled = command.IsEnabled;
            access.UpdatedAt = scope.UtcNow;
            await scope.Db.SaveChangesAsync(token);

            scope.MarkAccessChanged();
            scope.Audit(command.AccessId is null ? "Access.Created" : "Access.Updated", command.ActorUserId, "Access", access.Id);
            return Result.Success(access.Id);
        }, cancellationToken);

        if (saved.IsFailure)
        {
            return Result.Failure<AccessDto>(saved.Error);
        }

        var dto = await IdentitiesReadModels.ProjectAccesses(scope.Db.Accesses.AsNoTracking().Where(access => access.Id == saved.Value))
            .FirstAsync(cancellationToken);
        return Result.Success(dto);
    }
}
