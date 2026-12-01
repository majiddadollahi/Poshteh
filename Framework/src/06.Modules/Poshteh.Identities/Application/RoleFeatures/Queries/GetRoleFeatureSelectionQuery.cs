using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Identities.Application.Dtos;

namespace Poshteh.Identities.Application.RoleFeatures.Queries;

/// <summary>Every feature, flagged with whether the role has it (for a checkbox tree).</summary>
internal sealed record GetRoleFeatureSelectionQuery(long RoleId) : IQuery<IReadOnlyList<RoleFeatureSelectionDto>>;
