namespace Poshteh.Identities.Contracts.Credentials;

public enum IdentityCredentialStatus
{
    Succeeded = 1,
    InvalidCredentials = 2,
    LockedOut = 3,
    Inactive = 4
}
