namespace Poshteh.Identities.Contracts.Users;

/// <summary>Read access to users for other modules (profiles, notifications, ownership checks).</summary>
public interface IIdentityUserReader
{
    Task<IdentityUserInfo?> GetByIdAsync(long userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<IdentityUserInfo>> GetByIdsAsync(IReadOnlyCollection<long> userIds, CancellationToken cancellationToken = default);

    Task<IdentityUserInfo?> FindByUserNameAsync(string userName, CancellationToken cancellationToken = default);

    /// <summary><see langword="false"/> for unknown or deactivated users.</summary>
    Task<bool> IsActiveAsync(long userId, CancellationToken cancellationToken = default);

    /// <summary>Ids of the active users in an active role (e.g. notification recipients).</summary>
    Task<IReadOnlyList<long>> GetUserIdsInRoleAsync(string roleName, CancellationToken cancellationToken = default);
}
