namespace Poshteh.Identities.Application.Dtos;

/// <summary>What the initial setup created.</summary>
internal sealed record InitialSetupDto(long UserId, string UserName, int Roles, int Features, int Accesses);
