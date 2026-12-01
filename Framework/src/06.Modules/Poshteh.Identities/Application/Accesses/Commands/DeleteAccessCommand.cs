using Poshteh.Core.ApplicationService;
using Poshteh.Identities.Application.Common;

namespace Poshteh.Identities.Application.Accesses.Commands;

internal sealed record DeleteAccessCommand(long ActorUserId, long AccessId) : IdentityCommand<Unit>(ActorUserId);
