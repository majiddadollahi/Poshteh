using Poshteh.Core.ApplicationService;
using Poshteh.Identities.Application.Common;

namespace Poshteh.Identities.Application.Users.Commands;

internal sealed record DeleteUserCommand(long ActorUserId, long UserId) : IdentityCommand<Unit>(ActorUserId);
