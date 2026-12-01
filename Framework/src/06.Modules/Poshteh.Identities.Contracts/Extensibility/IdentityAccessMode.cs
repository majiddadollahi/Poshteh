namespace Poshteh.Identities.Contracts.Extensibility;

/// <summary>How an endpoint (access) is protected.</summary>
public enum IdentityAccessMode : byte
{
    /// <summary>Requires one of the features linked to the access.</summary>
    FeatureGated = 1,

    /// <summary>Any authenticated user.</summary>
    Authenticated = 2,

    /// <summary>No authentication required.</summary>
    Public = 3
}
