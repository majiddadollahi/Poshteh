using Poshteh.Core.ApplicationService;
using Poshteh.Identities.Application.Common;

namespace Poshteh.Identities.Application.Users.Commands;

internal sealed record SetUserActiveCommand(long ActorUserId, long UserId, bool IsActive) : IdentityCommand<Unit>(ActorUserId);
