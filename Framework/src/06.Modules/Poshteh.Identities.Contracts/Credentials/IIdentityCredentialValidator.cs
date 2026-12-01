namespace Poshteh.Identities.Contracts.Credentials;

/// <summary>
/// Lets the host's own login check a user name and password (with lockout) without the module issuing any
/// token or session. Unknown users and wrong passwords both return <see cref="IdentityCredentialStatus.InvalidCredentials"/>
/// with similar timing; <see cref="IdentityCredentialStatus.LockedOut"/> and <see cref="IdentityCredentialStatus.Inactive"/>
/// are returned only for the right password, so no result tells an anonymous caller that an account exists.
/// </summary>
public interface IIdentityCredentialValidator
{
    Task<IdentityCredentialResult> ValidateAsync(string userName, string password, CancellationToken cancellationToken = default);
}
