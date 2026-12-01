using Poshteh.Core.ApplicationService;
using Poshteh.Identities.Application.Common;

namespace Poshteh.Identities.Application.Users.Commands;

/// <summary>Adds (<paramref name="Assign"/> = true) or removes a role membership. Serves both the user and the role routes.</summary>
internal sealed record ChangeUserRoleCommand(long ActorUserId, long UserId, long RoleId, bool Assign) : IdentityCommand<Unit>(ActorUserId);
