using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Poshteh.Infra.Data.Sql.Command.Outbox;

/// <summary>
/// Background delivery of Outbox rows (registered by <c>AddOutboxProcessor</c>). Runs rounds of
/// <see cref="OutboxDispatcher.ProcessBatchAsync"/> back to back while full batches come in, otherwise waits
/// <see cref="OutboxOptions.PollingInterval"/>; deletes old processed rows every <see cref="OutboxOptions.CleanupInterval"/>.
/// Any number of instances may run against the same database.
/// </summary>
public sealed partial class OutboxProcessor(
    IServiceScopeFactory scopeFactory,
    OutboxEventTypeRegistry registry,
    IOptions<OutboxOptions> options,
    TimeProvider timeProvider,
    ILogger<OutboxProcessor> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        LogStarted(registry.Names.Count);
        var nextCleanup = DateTimeOffset.MinValue;

        while (!stoppingToken.IsCancellationRequested)
        {
            var claimed = 0;
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var dispatcher = scope.ServiceProvider.GetRequiredService<OutboxDispatcher>();
                claimed = await dispatcher.ProcessBatchAsync(stoppingToken);

                if (timeProvider.GetUtcNow() >= nextCleanup)
                {
                    var deleted = await dispatcher.DeleteProcessedAsync(stoppingToken);
                    if (deleted > 0)
                    {
                        LogCleaned(deleted);
                    }

                    nextCleanup = timeProvider.GetUtcNow() + settings.CleanupInterval;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // E.g. the database is unreachable: keep the service alive and try again after the interval.
                LogRoundFailed(exception);
            }

            if (claimed < settings.BatchSize)
            {
                try
                {
                    await Task.Delay(settings.PollingInterval, timeProvider, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Outbox processor started; {Count} event type(s) are allowed.")]
    private partial void LogStarted(int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Outbox processor deleted {Count} processed row(s) past the retention period.")]
    private partial void LogCleaned(int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox processing round failed; retrying after the polling interval.")]
    private partial void LogRoundFailed(Exception exception);
}
