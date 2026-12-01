using Poshteh.Core.ApplicationService;
using Poshteh.Identities.Application.Common;

namespace Poshteh.Identities.Application.Users.Commands;

/// <summary>An administrator sets a new password; the user's security stamp changes, so the host can revoke sessions.</summary>
internal sealed record ResetUserPasswordCommand(long ActorUserId, long UserId, string NewPassword) : IdentityCommand<Unit>(ActorUserId);
