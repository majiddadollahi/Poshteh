namespace Poshteh.Identities.Contracts.Extensibility;

/// <param name="Action">Stable action name, e.g. <c>User.Deactivated</c>.</param>
/// <param name="ActorUserId">The user who performed the action; <see langword="null"/> for system operations (seed).</param>
/// <param name="TargetType">E.g. <c>User</c>, <c>Role</c>, <c>Feature</c>, <c>Access</c>.</param>
/// <param name="TargetId">Identifier of the affected entity.</param>
/// <param name="OccurredOnUtc">When the change committed.</param>
/// <param name="Details">Optional extra facts. Never contains passwords or hashes.</param>
public sealed record IdentityAuditEntry(
    string Action,
    long? ActorUserId,
    string TargetType,
    string TargetId,
    DateTime OccurredOnUtc,
    IReadOnlyDictionary<string, string?>? Details = null);
