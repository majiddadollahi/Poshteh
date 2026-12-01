using Poshteh.Identities.Domain.Roles;

namespace Poshteh.Identities.Domain.Features;

internal sealed class RoleFeature
{
    public long RoleId { get; set; }

    public Role Role { get; set; } = null!;

    public long FeatureId { get; set; }

    public Feature Feature { get; set; } = null!;
}
