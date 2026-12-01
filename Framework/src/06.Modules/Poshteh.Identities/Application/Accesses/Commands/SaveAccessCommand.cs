using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Contracts.Extensibility;

namespace Poshteh.Identities.Application.Accesses.Commands;

/// <summary>Creates (<paramref name="AccessId"/> is <see langword="null"/>) or updates an endpoint access. The key is set on creation only.</summary>
internal sealed record SaveAccessCommand(
    long ActorUserId,
    long? AccessId,
    string? Key,
    string Title,
    string HttpMethod,
    string RoutePattern,
    IdentityAccessMode Mode,
    bool IsEnabled) : IdentityCommand<AccessDto>(ActorUserId);
