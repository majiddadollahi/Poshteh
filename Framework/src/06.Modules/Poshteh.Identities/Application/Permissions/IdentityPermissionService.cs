using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Poshteh.Identities.Contracts.Extensibility;
using Poshteh.Identities.Contracts.Permissions;
using Poshteh.Identities.Infrastructure.Caching;
using Poshteh.Identities.Infrastructure.Persistence;
using Poshteh.Identities.Registration;

namespace Poshteh.Identities.Application.Permissions;

internal sealed class IdentityPermissionService(
    IdentitiesDbContext dbContext,
    AccessCache cache,
    ILookupNormalizer normalizer,
    IOptions<IdentitiesOptions> options) : IIdentityPermissionService
{
    public async Task<bool> IsAdministratorAsync(long userId, CancellationToken cancellationToken = default) =>
        (await GetSnapshotAsync(userId, cancellationToken)).IsAdministrator;

    public async Task<bool> HasPermissionAsync(long userId, string permissionKey, CancellationToken cancellationToken = default)
    {
        var snapshot = await GetSnapshotAsync(userId, cancellationToken);
        return snapshot.IsAdministrator || snapshot.FeatureKeys.Contains(permissionKey);
    }

    public async Task<bool> HasAnyPermissionAsync(long userId, IEnumerable<string> permissionKeys, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(permissionKeys);

        var snapshot = await GetSnapshotAsync(userId, cancellationToken);
        return snapshot.IsAdministrator || permissionKeys.Any(snapshot.FeatureKeys.Contains);
    }

    public async Task<IReadOnlySet<string>> GetPermissionsAsync(long userId, CancellationToken cancellationToken = default) =>
        (await GetSnapshotAsync(userId, cancellationToken)).FeatureKeys;

    public async Task<IdentityEndpointAccessDecision> CheckEndpointAccessAsync(
        long? userId,
        string httpMethod,
        string routePattern,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(httpMethod);
        ArgumentNullException.ThrowIfNull(routePattern);

        var registry = await GetRegistryAsync(cancellationToken);
        if (!registry.TryGet(httpMethod, routePattern, out var entry))
        {
            return IdentityEndpointAccessDecision.NotRegistered;
        }

        if (entry.Mode == IdentityAccessMode.Public)
        {
            return IdentityEndpointAccessDecision.Allowed;
        }

        if (userId is not { } id)
        {
            return IdentityEndpointAccessDecision.Denied;
        }

        var snapshot = await GetSnapshotAsync(id, cancellationToken);
        if (!snapshot.IsActive)
        {
            return IdentityEndpointAccessDecision.Denied;
        }

        if (entry.Mode == IdentityAccessMode.Authenticated || snapshot.IsAdministrator)
        {
            return IdentityEndpointAccessDecision.Allowed;
        }

        return entry.FeatureKeys.Any(snapshot.FeatureKeys.Contains)
            ? IdentityEndpointAccessDecision.Allowed
            : IdentityEndpointAccessDecision.Denied;
    }

    public Task<long> GetAccessVersionAsync(CancellationToken cancellationToken = default) => ReadStampAsync(cancellationToken);

    internal async Task<PermissionSnapshot> GetSnapshotAsync(long userId, CancellationToken cancellationToken)
    {
        await cache.EnsureFreshAsync(ReadStampAsync, options.Value.AccessStampPollInterval, cancellationToken);
        if (cache.TryGetUser(userId, out var cached))
        {
            return cached;
        }

        var generation = cache.Generation;
        var snapshot = await ComputeSnapshotAsync(userId, cancellationToken);
        cache.SetUser(userId, snapshot, generation);
        return snapshot;
    }

    private async Task<PermissionSnapshot> ComputeSnapshotAsync(long userId, CancellationToken cancellationToken)
    {
        var isActive = await dbContext.Users.AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => (bool?)user.IsActive)
            .FirstOrDefaultAsync(cancellationToken);

        if (isActive != true)
        {
            return PermissionSnapshot.None;
        }

        var administratorName = normalizer.NormalizeName(options.Value.AdministratorRoleName);
        var activeRoles =
            from userRole in dbContext.UserRoles.AsNoTracking()
            join role in dbContext.Roles.AsNoTracking() on userRole.RoleId equals role.Id
            where userRole.UserId == userId && role.IsActive
            select role;

        var developerName = normalizer.NormalizeName(options.Value.DeveloperRoleName);
        var fullAccessRoles = await activeRoles
            .Where(role => role.NormalizedName == administratorName || role.NormalizedName == developerName)
            .Select(role => role.NormalizedName)
            .ToListAsync(cancellationToken);
        var isDeveloper = fullAccessRoles.Contains(developerName);
        var isAdministrator = fullAccessRoles.Count > 0;

        var keys = isAdministrator
            ? await dbContext.Features.AsNoTracking()
                .Where(feature => feature.IsEnabled && !feature.IsOrphaned)
                .Select(feature => feature.Key)
                .ToListAsync(cancellationToken)
            : await (
                from role in activeRoles
                join link in dbContext.RoleFeatures.AsNoTracking() on role.Id equals link.RoleId
                join feature in dbContext.Features.AsNoTracking() on link.FeatureId equals feature.Id
                where feature.IsEnabled && !feature.IsOrphaned
                select feature.Key)
                .Distinct()
                .ToListAsync(cancellationToken);

        return new PermissionSnapshot(true, isAdministrator, isDeveloper, keys.ToHashSet(StringComparer.Ordinal));
    }

    private async Task<EndpointRegistry> GetRegistryAsync(CancellationToken cancellationToken)
    {
        await cache.EnsureFreshAsync(ReadStampAsync, options.Value.AccessStampPollInterval, cancellationToken);
        if (cache.Registry is { } cached)
        {
            return cached;
        }

        var generation = cache.Generation;
        var accesses = await dbContext.Accesses.AsNoTracking()
            .Where(access => access.IsEnabled && !access.IsOrphaned)
            .Select(access => new
            {
                access.HttpMethod,
                access.RoutePattern,
                access.Mode,
                FeatureKeys = access.FeatureAccesses
                    .Where(link => link.Feature.IsEnabled && !link.Feature.IsOrphaned)
                    .Select(link => link.Feature.Key)
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        var entries = new Dictionary<string, EndpointRegistry.Entry>(StringComparer.Ordinal);
        foreach (var access in accesses)
        {
            entries[EndpointRegistry.IdentityOf(access.HttpMethod, access.RoutePattern)] =
                new EndpointRegistry.Entry(access.Mode, access.FeatureKeys.ToHashSet(StringComparer.Ordinal));
        }

        var registry = new EndpointRegistry(entries);
        cache.SetRegistry(registry, generation);
        return registry;
    }

    private Task<long> ReadStampAsync(CancellationToken cancellationToken) =>
        dbContext.AccessStamps.AsNoTracking()
            .Select(stamp => stamp.Version)
            .FirstOrDefaultAsync(cancellationToken);
}
