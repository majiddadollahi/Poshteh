using Poshteh.Identities.Domain.Accesses;

namespace Poshteh.Identities.Domain.Features;

internal sealed class FeatureAccess
{
    public long FeatureId { get; set; }

    public Feature Feature { get; set; } = null!;

    public long AccessId { get; set; }

    public Access Access { get; set; } = null!;
}
