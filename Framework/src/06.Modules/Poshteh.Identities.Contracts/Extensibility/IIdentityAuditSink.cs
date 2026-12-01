namespace Poshteh.Identities.Contracts.Extensibility;

/// <summary>
/// Receives sensitive operations after they commit. The default implementation writes to <c>ILogger</c>;
/// register your own implementation to persist an audit trail.
/// </summary>
public interface IIdentityAuditSink
{
    Task RecordAsync(IdentityAuditEntry entry, CancellationToken cancellationToken = default);
}
