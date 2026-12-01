using Poshteh.Core.ApplicationService;
using Poshteh.Identities.Application.Common;

namespace Poshteh.Identities.Application.Roles.Commands;

internal sealed record SetRoleActiveCommand(long ActorUserId, long RoleId, bool IsActive) : IdentityCommand<Unit>(ActorUserId);
