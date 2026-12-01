using Poshteh.Core.Domain;

namespace Poshteh.Identities.Contracts.Users;

/// <summary>Account operations the host's own flows need (registration, sign-in bookkeeping).</summary>
public interface IIdentityAccountService
{
    /// <summary>
    /// Creates an active user and returns its id. Fails with a stable error code (duplicate user name, weak
    /// password, unknown role). Roles are assigned without the escalation checks of the management API, so only
    /// call this from trusted host code.
    /// </summary>
    Task<Result<long>> CreateAccountAsync(CreateIdentityAccountRequest request, CancellationToken cancellationToken = default);

    /// <summary>Records a successful sign-in performed by the host's authentication.</summary>
    Task RecordSignInAsync(long userId, CancellationToken cancellationToken = default);
}
