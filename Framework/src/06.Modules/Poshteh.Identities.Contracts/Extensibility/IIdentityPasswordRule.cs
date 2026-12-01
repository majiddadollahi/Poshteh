namespace Poshteh.Identities.Contracts.Extensibility;

/// <summary>Additional password rule on top of the configured length and character policy.</summary>
public interface IIdentityPasswordRule
{
    /// <returns>Message codes of the violated rules; empty when the password is acceptable.</returns>
    IReadOnlyList<string> Validate(string password, string userName);
}
