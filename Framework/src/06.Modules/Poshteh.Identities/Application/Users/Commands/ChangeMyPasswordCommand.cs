using Poshteh.Core.ApplicationService;
using Poshteh.Identities.Application.Common;

namespace Poshteh.Identities.Application.Users.Commands;

internal sealed record ChangeMyPasswordCommand(long ActorUserId, string CurrentPassword, string NewPassword) : IdentityCommand<Unit>(ActorUserId);
