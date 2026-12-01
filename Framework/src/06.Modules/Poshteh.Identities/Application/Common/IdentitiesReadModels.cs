using Microsoft.EntityFrameworkCore;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Domain.Accesses;
using Poshteh.Identities.Domain.Features;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Common;

/// <summary>Shared read projections used by query and command handlers.</summary>
internal static class IdentitiesReadModels
{
    public static async Task<UserDto?> LoadUserAsync(IdentitiesDbContext dbContext, long userId, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var roles = await (
            from link in dbContext.UserRoles.AsNoTracking()
            join role in dbContext.Roles.AsNoTracking() on link.RoleId equals role.Id
            where link.UserId == userId
            orderby role.Name
            select new RoleSummaryDto(role.Id, role.Name!, role.IsActive)).ToListAsync(cancellationToken);

        return new UserDto(user.Id, user.UserName ?? string.Empty, user.Email, user.PhoneNumber, user.FirstName, user.LastName,
            user.DisplayName, user.IsActive, user.RegisteredAt, user.LastSignInAt, user.ProfilePictureUrl, roles);
    }

    public static Task<RoleDto?> LoadRoleAsync(IdentitiesDbContext dbContext, long roleId, CancellationToken cancellationToken) =>
        dbContext.Roles.AsNoTracking()
            .Where(role => role.Id == roleId)
            .Select(role => new RoleDto(role.Id, role.Name!, role.Description, role.IsSystemRole, role.IsActive, role.UserRoles.Count))
            .FirstOrDefaultAsync(cancellationToken);

    public static FeatureDto ToDto(Feature feature) =>
        new(feature.Id, feature.Key, feature.Title, feature.IsEnabled, feature.ParentId, feature.IsDependent, feature.SortOrder, feature.Source, feature.IsOrphaned);

    public static IQueryable<AccessDto> ProjectAccesses(IQueryable<Access> accesses) =>
        accesses.Select(access => new AccessDto(
            access.Id,
            access.Key,
            access.Title,
            access.Source,
            access.HttpMethod,
            access.RoutePattern,
            access.Mode,
            access.IsEnabled,
            access.IsOrphaned,
            access.FeatureAccesses.Select(link => link.FeatureId).ToList()));

    public static int ClampPage(int page) => page < 1 ? 1 : page;

    public static int ClampPageSize(int pageSize, int maxPageSize) =>
        pageSize < 1 ? Math.Min(20, maxPageSize) : Math.Min(pageSize, maxPageSize);
}
