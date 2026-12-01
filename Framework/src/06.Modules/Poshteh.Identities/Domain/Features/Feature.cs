namespace Poshteh.Identities.Domain.Features;

/// <summary>A grantable permission, organized as a tree. Its <see cref="Key"/> is what authorization checks use.</summary>
internal sealed class Feature
{
    public long Id { get; set; }

    public string Key { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public bool IsEnabled { get; set; } = true;

    public long? ParentId { get; set; }

    public Feature? Parent { get; set; }

    public ICollection<Feature> Children { get; } = new List<Feature>();

    /// <summary>Display hint carried over from the reference model; it has no effect on evaluation.</summary>
    public bool IsDependent { get; set; }

    public int SortOrder { get; set; }

    /// <summary>The contributor that declared it; <see langword="null"/> when created through the API.</summary>
    public string? Source { get; set; }

    /// <summary>Declared by a contributor that no longer declares it. Orphaned features grant nothing.</summary>
    public bool IsOrphaned { get; set; }

    public ICollection<RoleFeature> RoleFeatures { get; } = new List<RoleFeature>();

    public ICollection<FeatureAccess> FeatureAccesses { get; } = new List<FeatureAccess>();
}
