namespace Poshteh.Identities.Api.Requests;

internal sealed record UpdateFeatureRequest(string Title, long? ParentId, bool IsEnabled = true, bool IsDependent = false, int SortOrder = 0);
