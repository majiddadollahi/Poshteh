namespace Poshteh.Identities.Contracts.Credentials;

/// <summary>Outcome of a credential check. <see cref="UserId"/> is set only when the check succeeded.</summary>
public sealed record IdentityCredentialResult(IdentityCredentialStatus Status, long? UserId)
{
    public bool Succeeded => Status == IdentityCredentialStatus.Succeeded;
}
