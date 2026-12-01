namespace Poshteh.Shared.Kernel.Users;

/// <summary>Provides the stable identifier of the user responsible for the current operation.</summary>
public interface ICurrentUser
{
    string? UserId { get; }
}

/// <summary>Fallback identity used for background work and hosts that do not register a user accessor.</summary>
public sealed class SystemCurrentUser : ICurrentUser
{
    public string UserId => "system";
}
