namespace Poshteh.Identities.Api.Requests;

internal sealed record CreateFeatureRequest(string Key, string Title, long? ParentId, bool IsEnabled = true, bool IsDependent = false, int SortOrder = 0);
