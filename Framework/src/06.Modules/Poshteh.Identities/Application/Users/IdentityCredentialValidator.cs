using Microsoft.AspNetCore.Identity;
using Poshteh.Identities.Contracts.Credentials;
using Poshteh.Identities.Domain.Users;

namespace Poshteh.Identities.Application.Users;

/// <summary>
/// Checks credentials with lockout without revealing whether an account exists:
/// <list type="bullet">
/// <item>an unknown user name still verifies the password against a dummy hash, so it costs the same as a wrong password;</item>
/// <item><see cref="IdentityCredentialStatus.LockedOut"/> and <see cref="IdentityCredentialStatus.Inactive"/> are reported
/// only after the right password; otherwise every failure is <see cref="IdentityCredentialStatus.InvalidCredentials"/>.</item>
/// </list>
/// A locked-out account does not count further failures (as <c>SignInManager</c>), so the lockout end does not move.
/// </summary>
internal sealed class IdentityCredentialValidator(UserManager<User> userManager) : IIdentityCredentialValidator
{
    private static readonly IdentityCredentialResult Invalid = new(IdentityCredentialStatus.InvalidCredentials, null);
    private static readonly User DummyUser = new();
    private static string? _dummyHash;

    public async Task<IdentityCredentialResult> ValidateAsync(string userName, string password, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrEmpty(password))
        {
            return Invalid;
        }

        var user = await userManager.FindByNameAsync(userName.Trim());
        if (user is null)
        {
            // Same hashing work as a real account, so response time does not tell whether the user exists.
            userManager.PasswordHasher.VerifyHashedPassword(DummyUser, DummyHash(), password);
            return Invalid;
        }

        var lockedOut = userManager.SupportsUserLockout && await userManager.IsLockedOutAsync(user);
        if (!await userManager.CheckPasswordAsync(user, password))
        {
            if (userManager.SupportsUserLockout && !lockedOut)
            {
                await userManager.AccessFailedAsync(user);
            }

            return Invalid;
        }

        if (lockedOut)
        {
            return new IdentityCredentialResult(IdentityCredentialStatus.LockedOut, null);
        }

        if (!user.IsActive)
        {
            return new IdentityCredentialResult(IdentityCredentialStatus.Inactive, null);
        }

        if (userManager.SupportsUserLockout)
        {
            await userManager.ResetAccessFailedCountAsync(user);
        }

        return new IdentityCredentialResult(IdentityCredentialStatus.Succeeded, user.Id);
    }

    private string DummyHash() =>
        _dummyHash ??= userManager.PasswordHasher.HashPassword(DummyUser, Guid.NewGuid().ToString("N"));
}
