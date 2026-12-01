using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Poshteh.Identities.Contracts.Users;
using Poshteh.Identities.Domain.Users;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Users;

internal sealed class IdentityUserReader(IdentitiesDbContext dbContext, ILookupNormalizer normalizer) : IIdentityUserReader
{
    public async Task<IdentityUserInfo?> GetByIdAsync(long userId, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken);
        return user is null ? null : ToInfo(user);
    }

    public async Task<IReadOnlyList<IdentityUserInfo>> GetByIdsAsync(IReadOnlyCollection<long> userIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(userIds);
        if (userIds.Count == 0)
        {
            return [];
        }

        var ids = userIds.Distinct().ToArray();
        var users = await dbContext.Users.AsNoTracking().Where(user => ids.Contains(user.Id)).ToListAsync(cancellationToken);
        return users.Select(ToInfo).ToList();
    }

    public async Task<IdentityUserInfo?> FindByUserNameAsync(string userName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userName))
        {
            return null;
        }

        var normalized = normalizer.NormalizeName(userName);
        var user = await dbContext.Users.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.NormalizedUserName == normalized, cancellationToken);
        return user is null ? null : ToInfo(user);
    }

    public Task<bool> IsActiveAsync(long userId, CancellationToken cancellationToken = default) =>
        dbContext.Users.AsNoTracking().AnyAsync(user => user.Id == userId && user.IsActive, cancellationToken);

    public async Task<IReadOnlyList<long>> GetUserIdsInRoleAsync(string roleName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(roleName))
        {
            return [];
        }

        var normalized = normalizer.NormalizeName(roleName);
        return await (
            from userRole in dbContext.UserRoles.AsNoTracking()
            join role in dbContext.Roles.AsNoTracking() on userRole.RoleId equals role.Id
            join user in dbContext.Users.AsNoTracking() on userRole.UserId equals user.Id
            where role.NormalizedName == normalized && role.IsActive && user.IsActive
            select user.Id).ToListAsync(cancellationToken);
    }

    internal static IdentityUserInfo ToInfo(User user) =>
        new(user.Id, user.UserName ?? string.Empty, user.Email, user.PhoneNumber, user.FirstName, user.LastName,
            user.DisplayName, user.IsActive, user.RegisteredAt, user.LastSignInAt);
}
