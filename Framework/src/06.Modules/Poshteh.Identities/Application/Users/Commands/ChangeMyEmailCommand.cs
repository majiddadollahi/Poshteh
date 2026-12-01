using Poshteh.Core.ApplicationService;
using Poshteh.Identities.Application.Common;

namespace Poshteh.Identities.Application.Users.Commands;

/// <summary>
/// The signed-in user changes (or clears, with an empty value) their own email after proving the current password.
/// The email becomes unconfirmed and the security stamp changes, so the host can revoke other sessions.
/// </summary>
internal sealed record ChangeMyEmailCommand(long ActorUserId, string CurrentPassword, string? NewEmail) : IdentityCommand<Unit>(ActorUserId);
