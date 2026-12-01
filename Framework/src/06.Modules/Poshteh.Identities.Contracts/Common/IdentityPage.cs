namespace Poshteh.Identities.Contracts.Common;

/// <summary>One page of a list result. <see cref="Page"/> is 1-based.</summary>
public sealed record IdentityPage<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize);
