using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Application.Security;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Domain.Roles;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Roles.Commands;

internal sealed class SaveRoleCommandHandler(
    IdentitiesWriteScope scope,
    ILookupNormalizer normalizer,
    IdentitiesAccessGuard guard) : ICommandHandler<SaveRoleCommand, RoleDto>
{
    public async Task<Result<RoleDto>> Handle(SaveRoleCommand command, CancellationToken cancellationToken = default)
    {
        var saved = await scope.ExecuteAsync(async token =>
        {
            var name = command.Name.Trim();
            var normalized = normalizer.NormalizeName(name);
            var duplicate = await scope.Db.Roles.AnyAsync(
                role => role.NormalizedName == normalized && role.Id != (command.RoleId ?? 0), token);
            if (duplicate)
            {
                return Result.Failure<long>(IdentitiesErrors.RoleAlreadyExists);
            }

            Role role;
            if (command.RoleId is { } roleId)
            {
                var existing = await scope.Db.Roles.FirstOrDefaultAsync(candidate => candidate.Id == roleId, token);
                if (existing is null)
                {
                    return Result.Failure<long>(IdentitiesErrors.RoleNotFound);
                }

                if ((existing.IsSystemRole || guard.IsAdministratorRole(existing)) && existing.NormalizedName != normalized)
                {
                    return Result.Failure<long>(IdentitiesErrors.SystemRoleProtected);
                }

                var allowed = await guard.CanManageRoleAsync(command.ActorUserId, existing, token);
                if (allowed.IsFailure)
                {
                    return Result.Failure<long>(allowed.Error);
                }

                role = existing;
                role.Name = name;
                role.NormalizedName = normalized;
                role.Description = command.Description?.Trim();
                role.ConcurrencyStamp = Guid.NewGuid().ToString();
                await scope.Db.SaveChangesAsync(token);
                scope.Audit("Role.Updated", command.ActorUserId, "Role", role.Id);
            }
            else
            {
                role = new Role
                {
                    Name = name,
                    NormalizedName = normalized,
                    Description = command.Description?.Trim(),
                    IsActive = true,
                    ConcurrencyStamp = Guid.NewGuid().ToString()
                };
                scope.Db.Roles.Add(role);
                await scope.Db.SaveChangesAsync(token);
                scope.Audit("Role.Created", command.ActorUserId, "Role", role.Id);
            }

            return Result.Success(role.Id);
        }, cancellationToken);

        if (saved.IsFailure)
        {
            return Result.Failure<RoleDto>(saved.Error);
        }

        return Result.Success((await IdentitiesReadModels.LoadRoleAsync(scope.Db, saved.Value, cancellationToken))!);
    }
}
