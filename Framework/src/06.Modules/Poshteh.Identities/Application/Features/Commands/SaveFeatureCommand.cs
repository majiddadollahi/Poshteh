using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Application.Dtos;

namespace Poshteh.Identities.Application.Features.Commands;

/// <summary>
/// Creates (<paramref name="FeatureId"/> is <see langword="null"/>) or updates a feature. The key is set on
/// creation only; it is what authorization checks use, so it never changes.
/// </summary>
internal sealed record SaveFeatureCommand(
    long ActorUserId,
    long? FeatureId,
    string? Key,
    string Title,
    long? ParentId,
    bool IsEnabled,
    bool IsDependent,
    int SortOrder) : IdentityCommand<FeatureDto>(ActorUserId);
