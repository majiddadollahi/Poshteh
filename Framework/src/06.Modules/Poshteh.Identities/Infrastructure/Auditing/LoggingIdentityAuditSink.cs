using Microsoft.Extensions.Logging;
using Poshteh.Identities.Contracts.Extensibility;

namespace Poshteh.Identities.Infrastructure.Auditing;

/// <summary>Default audit sink: structured log entries. Replace it by registering your own <see cref="IIdentityAuditSink"/>.</summary>
internal sealed partial class LoggingIdentityAuditSink(ILogger<LoggingIdentityAuditSink> logger) : IIdentityAuditSink
{
    public Task RecordAsync(IdentityAuditEntry entry, CancellationToken cancellationToken = default)
    {
        Log(logger, entry.Action, entry.ActorUserId, entry.TargetType, entry.TargetId, entry.OccurredOnUtc);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Identities audit: {Action} by {ActorUserId} on {TargetType} {TargetId} at {OccurredOnUtc:O}")]
    private static partial void Log(ILogger logger, string action, long? actorUserId, string targetType, string targetId, DateTime occurredOnUtc);
}
