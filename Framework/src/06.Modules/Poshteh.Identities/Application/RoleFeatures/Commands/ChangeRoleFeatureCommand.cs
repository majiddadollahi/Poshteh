using Poshteh.Core.ApplicationService;
using Poshteh.Identities.Application.Common;

namespace Poshteh.Identities.Application.RoleFeatures.Commands;

/// <summary>Grants or revokes a feature for a role; with <paramref name="IncludeDescendants"/> the whole subtree.</summary>
internal sealed record ChangeRoleFeatureCommand(long ActorUserId, long RoleId, long FeatureId, bool Assign, bool IncludeDescendants)
    : IdentityCommand<Unit>(ActorUserId);
