namespace Poshteh.Identities.Application.Dtos;

/// <param name="IsInitialized">The database already has users, roles, features or accesses.</param>
/// <param name="IsSetupEnabled">A setup key is configured, so <c>POST initial</c> can run (on an empty database).</param>
internal sealed record InitialSetupStatusDto(bool IsInitialized, bool IsSetupEnabled);
