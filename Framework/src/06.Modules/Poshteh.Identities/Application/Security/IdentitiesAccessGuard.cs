using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Poshteh.Core.Domain;
using Poshteh.Identities.Contracts.Permissions;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Domain.Roles;
using Poshteh.Identities.Infrastructure.Persistence;
using Poshteh.Identities.Registration;

namespace Poshteh.Identities.Application.Security;

/// <summary>
/// Escalation, developer and last-administrator/last-developer rules (ADR-06), enforced inside the write transaction
/// of the handler. Escalation rules apply only when <see cref="IdentitiesOptions.EnforcePermissions"/> is on; the
/// developer rule (only a developer manages the developer role and its members) and the last-administrator and
/// last-developer rules always apply.
/// </summary>
internal sealed class IdentitiesAccessGuard(
    IIdentityPermissionService permissions,
    IdentitiesDbContext db,
    ILookupNormalizer normalizer,
    IOptions<IdentitiesOptions> options)
{
    public string AdministratorRoleNormalizedName => normalizer.NormalizeName(options.Value.AdministratorRoleName);

    public string DeveloperRoleNormalizedName => normalizer.NormalizeName(options.Value.DeveloperRoleName);

    public string PublicRoleNormalizedName => normalizer.NormalizeName(options.Value.PublicRoleName);

    public bool IsAdministratorRole(Role role) =>
        string.Equals(role.NormalizedName, AdministratorRoleNormalizedName, StringComparison.Ordinal);

    public bool IsDeveloperRole(Role role) =>
        string.Equals(role.NormalizedName, DeveloperRoleNormalizedName, StringComparison.Ordinal);

    /// <summary>
    /// Roles whose membership only an administrator may change: the administrator role and every system role except
    /// the public role, which is a baseline role (still not renamable or deletable).
    /// </summary>
    private bool IsProtectedRole(Role role) =>
        IsAdministratorRole(role) ||
        (role.IsSystemRole && !string.Equals(role.NormalizedName, PublicRoleNormalizedName, StringComparison.Ordinal));

    public async Task<Result> CanChangeMembershipAsync(long actorUserId, long targetUserId, Role role, IdentitiesDbContext dbContext, CancellationToken cancellationToken)
    {
        var developerOnly = IsDeveloperRole(role) || await IsDeveloperMemberAsync(targetUserId, dbContext, cancellationToken);
        if (developerOnly && !await IsActiveDeveloperAsync(actorUserId, dbContext, cancellationToken))
        {
            return Result.Failure(IdentitiesErrors.DeveloperRoleForbidden);
        }

        if (!options.Value.EnforcePermissions)
        {
            return Result.Success();
        }

        if (actorUserId == targetUserId)
        {
            return Result.Failure(IdentitiesErrors.SelfRoleChangeForbidden);
        }

        if (await permissions.IsAdministratorAsync(actorUserId, cancellationToken))
        {
            return Result.Success();
        }

        if (IsProtectedRole(role))
        {
            return Result.Failure(IdentitiesErrors.AdministratorRoleForbidden);
        }

        var roleKeys = await dbContext.RoleFeatures.AsNoTracking()
            .Where(link => link.RoleId == role.Id)
            .Select(link => link.Feature.Key)
            .ToListAsync(cancellationToken);

        return await HoldsAllAsync(actorUserId, roleKeys, cancellationToken)
            ? Result.Success()
            : Result.Failure(IdentitiesErrors.RoleEscalationForbidden);
    }

    public async Task<Result> CanGrantFeaturesAsync(long actorUserId, Role role, IReadOnlyCollection<string> featureKeys, CancellationToken cancellationToken)
    {
        if (IsDeveloperRole(role) && !await IsActiveDeveloperAsync(actorUserId, db, cancellationToken))
        {
            return Result.Failure(IdentitiesErrors.DeveloperRoleForbidden);
        }

        if (!options.Value.EnforcePermissions || await permissions.IsAdministratorAsync(actorUserId, cancellationToken))
        {
            return Result.Success();
        }

        if (IsAdministratorRole(role) || role.IsSystemRole)
        {
            return Result.Failure(IdentitiesErrors.AdministratorRoleForbidden);
        }

        return await HoldsAllAsync(actorUserId, featureKeys, cancellationToken)
            ? Result.Success()
            : Result.Failure(IdentitiesErrors.FeatureEscalationForbidden);
    }

    /// <summary>
    /// A member of the developer role can be managed only by a developer. Otherwise a non-administrator may manage
    /// only a user whose effective permissions are a subset of their own, and membership in the administrator role or
    /// any system role other than the public role always makes the target administrator-only.
    /// </summary>
    public async Task<Result> CanManageUserAsync(
        long actorUserId,
        long targetUserId,
        IdentitiesDbContext dbContext,
        CancellationToken cancellationToken)
    {
        if (await IsDeveloperMemberAsync(targetUserId, dbContext, cancellationToken) &&
            !await IsActiveDeveloperAsync(actorUserId, dbContext, cancellationToken))
        {
            return Result.Failure(IdentitiesErrors.DeveloperRoleForbidden);
        }

        if (!options.Value.EnforcePermissions || await permissions.IsAdministratorAsync(actorUserId, cancellationToken))
        {
            return Result.Success();
        }

        var administratorName = AdministratorRoleNormalizedName;
        var publicName = PublicRoleNormalizedName;
        var targetHasProtectedRole = await (
            from userRole in dbContext.UserRoles.AsNoTracking()
            join role in dbContext.Roles.AsNoTracking() on userRole.RoleId equals role.Id
            where userRole.UserId == targetUserId &&
                  ((role.IsSystemRole && role.NormalizedName != publicName) || role.NormalizedName == administratorName)
            select userRole.UserId).AnyAsync(cancellationToken);

        if (targetHasProtectedRole)
        {
            return Result.Failure(IdentitiesErrors.UserManagementForbidden);
        }

        var targetFeatureKeys = await (
            from userRole in dbContext.UserRoles.AsNoTracking()
            join role in dbContext.Roles.AsNoTracking() on userRole.RoleId equals role.Id
            join roleFeature in dbContext.RoleFeatures.AsNoTracking() on role.Id equals roleFeature.RoleId
            join feature in dbContext.Features.AsNoTracking() on roleFeature.FeatureId equals feature.Id
            where userRole.UserId == targetUserId && role.IsActive && feature.IsEnabled && !feature.IsOrphaned
            select feature.Key)
            .Distinct()
            .ToListAsync(cancellationToken);

        return await HoldsAllAsync(actorUserId, targetFeatureKeys, cancellationToken)
            ? Result.Success()
            : Result.Failure(IdentitiesErrors.UserFeatureEscalationForbidden);
    }

    /// <summary>
    /// Access and feature definitions are authorization policy. Mutating that policy is restricted to a full
    /// administrator (administrator or developer role); granting Permissions.* to a role does not permit that role to
    /// rewrite its own boundary.
    /// </summary>
    public async Task<Result> CanAdministerPermissionsAsync(long actorUserId, CancellationToken cancellationToken)
    {
        if (!options.Value.EnforcePermissions || await permissions.IsAdministratorAsync(actorUserId, cancellationToken))
        {
            return Result.Success();
        }

        return Result.Failure(IdentitiesErrors.PermissionAdministrationForbidden);
    }

    /// <summary>Only a developer may edit the developer role; only an administrator may edit any other system role.</summary>
    public async Task<Result> CanManageRoleAsync(long actorUserId, Role role, CancellationToken cancellationToken)
    {
        if (IsDeveloperRole(role) && !await IsActiveDeveloperAsync(actorUserId, db, cancellationToken))
        {
            return Result.Failure(IdentitiesErrors.DeveloperRoleForbidden);
        }

        if (!options.Value.EnforcePermissions || !(role.IsSystemRole || IsAdministratorRole(role)))
        {
            return Result.Success();
        }

        return await permissions.IsAdministratorAsync(actorUserId, cancellationToken)
            ? Result.Success()
            : Result.Failure(IdentitiesErrors.AdministratorRoleForbidden);
    }

    public Task<bool> IsActiveAdministratorAsync(long userId, IdentitiesDbContext dbContext, CancellationToken cancellationToken) =>
        IsActiveMemberAsync(userId, AdministratorRoleNormalizedName, dbContext, cancellationToken);

    public Task<bool> IsActiveDeveloperAsync(long userId, IdentitiesDbContext dbContext, CancellationToken cancellationToken) =>
        IsActiveMemberAsync(userId, DeveloperRoleNormalizedName, dbContext, cancellationToken);

    /// <summary>
    /// Fails when no other active user would keep an active administrator role. Every caller first takes one
    /// exclusive application lock owned by the current transaction, so concurrent "remove an administrator"
    /// operations run one after another and each one counts the state the previous one committed (two
    /// administrators removing each other at the same time cannot both succeed). A single lock resource also
    /// means no deadlock between them.
    /// </summary>
    public Task<Result> EnsureAnotherAdministratorAsync(long excludedUserId, IdentitiesDbContext dbContext, CancellationToken cancellationToken) =>
        EnsureAnotherMemberAsync(excludedUserId, AdministratorRoleNormalizedName, IdentitiesErrors.LastAdministrator, dbContext, cancellationToken);

    /// <summary>The last-developer counterpart of <see cref="EnsureAnotherAdministratorAsync"/> (same lock).</summary>
    public Task<Result> EnsureAnotherDeveloperAsync(long excludedUserId, IdentitiesDbContext dbContext, CancellationToken cancellationToken) =>
        EnsureAnotherMemberAsync(excludedUserId, DeveloperRoleNormalizedName, IdentitiesErrors.LastDeveloper, dbContext, cancellationToken);

    private static async Task<Result> EnsureAnotherMemberAsync(long excludedUserId, string roleName, Error lastMemberError, IdentitiesDbContext dbContext, CancellationToken cancellationToken)
    {
        var lockResult = new SqlParameter("@result", SqlDbType.Int) { Direction = ParameterDirection.Output };
        await dbContext.Database.ExecuteSqlRawAsync(
            "EXEC @result = sp_getapplock @Resource = N'Poshteh.Identities.Administrators', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 15000",
            [lockResult],
            cancellationToken);
        if ((int)lockResult.Value < 0)
        {
            throw new TimeoutException("Identities: timed out waiting for the administrators lock.");
        }

        var remaining = await dbContext.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS [Value]
            FROM [identity].[UserRoles] AS ur
            INNER JOIN [identity].[Roles] AS r ON r.[Id] = ur.[RoleId]
            INNER JOIN [identity].[Users] AS u ON u.[Id] = ur.[UserId]
            WHERE r.[NormalizedName] = {roleName} AND r.[IsActive] = 1 AND u.[IsActive] = 1 AND ur.[UserId] <> {excludedUserId}
            """).SingleAsync(cancellationToken);

        return remaining > 0 ? Result.Success() : Result.Failure(lastMemberError);
    }

    private static Task<bool> IsActiveMemberAsync(long userId, string roleName, IdentitiesDbContext dbContext, CancellationToken cancellationToken) =>
        (from userRole in dbContext.UserRoles
         join role in dbContext.Roles on userRole.RoleId equals role.Id
         join user in dbContext.Users on userRole.UserId equals user.Id
         where userRole.UserId == userId && role.NormalizedName == roleName && role.IsActive && user.IsActive
         select userRole.UserId).AnyAsync(cancellationToken);

    /// <summary>Membership regardless of activation: an inactive developer is still out of reach for non-developers.</summary>
    private Task<bool> IsDeveloperMemberAsync(long userId, IdentitiesDbContext dbContext, CancellationToken cancellationToken)
    {
        var developerName = DeveloperRoleNormalizedName;
        return (
            from userRole in dbContext.UserRoles
            join role in dbContext.Roles on userRole.RoleId equals role.Id
            where userRole.UserId == userId && role.NormalizedName == developerName
            select userRole.UserId).AnyAsync(cancellationToken);
    }

    private async Task<bool> HoldsAllAsync(long actorUserId, IEnumerable<string> keys, CancellationToken cancellationToken)
    {
        var held = await permissions.GetPermissionsAsync(actorUserId, cancellationToken);
        return keys.All(held.Contains);
    }
}
