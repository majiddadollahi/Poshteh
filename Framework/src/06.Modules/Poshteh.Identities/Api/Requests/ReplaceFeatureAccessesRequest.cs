namespace Poshteh.Identities.Api.Requests;

internal sealed record ReplaceFeatureAccessesRequest(IReadOnlyList<long> AccessIds);
