using Poshteh.Core.ApplicationService;
using Poshteh.Identities.Application.Common;

namespace Poshteh.Identities.Application.Roles.Commands;

internal sealed record DeleteRoleCommand(long ActorUserId, long RoleId) : IdentityCommand<Unit>(ActorUserId);
