using Poshteh.Identities.Contracts.Extensibility;
using Poshteh.Identities.Domain.Features;

namespace Poshteh.Identities.Domain.Accesses;

/// <summary>An endpoint (HTTP method + route template) and how it is protected.</summary>
internal sealed class Access
{
    public long Id { get; set; }

    public string Key { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    /// <summary>The contributor that declared it; <see langword="null"/> when created through the API.</summary>
    public string? Source { get; set; }

    /// <summary>Upper-case HTTP method.</summary>
    public string HttpMethod { get; set; } = string.Empty;

    /// <summary>Route template without leading or trailing slash.</summary>
    public string RoutePattern { get; set; } = string.Empty;

    public IdentityAccessMode Mode { get; set; } = IdentityAccessMode.FeatureGated;

    public bool IsEnabled { get; set; } = true;

    public bool IsOrphaned { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public ICollection<FeatureAccess> FeatureAccesses { get; } = new List<FeatureAccess>();
}
