using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Poshteh.Core.ApplicationService.DependencyInjection;
using Poshteh.Core.Contract.Outbox;
using Poshteh.Infra.Data.Sql.Command.DependencyInjection;
using Poshteh.Infra.Data.Sql.Command.Outbox;

namespace Poshteh.Infra.Data.Sql.Tests;

public sealed class OutboxProcessorTests
{
    private static ManualTimeProvider Clock() => new(DateTimeOffset.UtcNow.AddMinutes(1));

    // ---- Exactly one delivery after commit, including a restart --------------------------------------------------

    [Fact]
    public Task Sqlite_CommittedEvents_AreDeliveredOnce_AcrossRestart() => CommittedEventsAreDeliveredOnceAcrossRestart("sqlite");

    [DatabaseFact(DatabaseProvider.SqlServer)]
    public Task SqlServer_CommittedEvents_AreDeliveredOnce_AcrossRestart() => CommittedEventsAreDeliveredOnceAcrossRestart("sqlserver");

    [DatabaseFact(DatabaseProvider.PostgreSql)]
    public Task Postgres_CommittedEvents_AreDeliveredOnce_AcrossRestart() => CommittedEventsAreDeliveredOnceAcrossRestart("postgres");

    private static async Task CommittedEventsAreDeliveredOnceAcrossRestart(string provider)
    {
        await using var database = await OutboxDatabase.CreateAsync(provider);
        var first = database.CreateServices();
        var ids = await OutboxDatabase.SaveWidgetsAsync(first, 3);

        Assert.Equal(3, await OutboxDatabase.DrainAsync(first));
        Assert.Equal(0, await OutboxDatabase.DrainAsync(first));

        // A brand-new instance (process restart) finds nothing left to deliver.
        var restarted = database.CreateServices();
        Assert.Equal(0, await OutboxDatabase.DrainAsync(restarted));

        Assert.Equal(3, ids.Count);
        Assert.All(ids, id => Assert.Equal(1, database.Log.CountByEventId[id]));
        Assert.All(database.Log.Deliveries, delivery =>
        {
            Assert.Equal("Tests.WidgetCreated", delivery.Context.EventName);
            Assert.Equal(1, delivery.Context.Attempt);
            Assert.StartsWith("widget-", delivery.Event.Name, StringComparison.Ordinal);
        });
        Assert.All(await database.RowsAsync(), row =>
        {
            Assert.Equal(OutboxEventStatus.Processed, row.Status);
            Assert.NotNull(row.ProcessedOn);
            Assert.Null(row.LockId);
            Assert.Equal("Tests.WidgetCreated", row.EventTypeName);
        });
    }

    // ---- Two instances at the same time ---------------------------------------------------------------------------

    [Fact]
    public Task Sqlite_TwoInstancesAtOnce_DeliverEachEventOnce() => TwoInstancesAtOnceDeliverEachEventOnce("sqlite");

    [DatabaseFact(DatabaseProvider.SqlServer)]
    public Task SqlServer_TwoInstancesAtOnce_DeliverEachEventOnce() => TwoInstancesAtOnceDeliverEachEventOnce("sqlserver");

    [DatabaseFact(DatabaseProvider.PostgreSql)]
    public Task Postgres_TwoInstancesAtOnce_DeliverEachEventOnce() => TwoInstancesAtOnceDeliverEachEventOnce("postgres");

    private static async Task TwoInstancesAtOnceDeliverEachEventOnce(string provider)
    {
        await using var database = await OutboxDatabase.CreateAsync(provider);
        var first = database.CreateServices(options => options.BatchSize = 7);
        var second = database.CreateServices(options => options.BatchSize = 7);
        var ids = await OutboxDatabase.SaveWidgetsAsync(first, 200);

        var claimed = await Task.WhenAll(
            Task.Run(() => OutboxDatabase.DrainAsync(first)),
            Task.Run(() => OutboxDatabase.DrainAsync(second)));

        Assert.Equal(200, claimed.Sum());
        Assert.Equal(200, database.Log.CountByEventId.Count);
        Assert.All(ids, id => Assert.Equal(1, database.Log.CountByEventId[id]));
        Assert.All(await database.RowsAsync(), row => Assert.Equal(OutboxEventStatus.Processed, row.Status));
    }

    // ---- Allowlist: unregistered names are a controlled failure, never a type load ------------------------------

    [Fact]
    public Task Sqlite_UnregisteredEventName_IsDeadLettered_WithoutLoadingTheType() => UnregisteredEventNameIsDeadLettered("sqlite");

    [DatabaseFact(DatabaseProvider.SqlServer)]
    public Task SqlServer_UnregisteredEventName_IsDeadLettered_WithoutLoadingTheType() => UnregisteredEventNameIsDeadLettered("sqlserver");

    [DatabaseFact(DatabaseProvider.PostgreSql)]
    public Task Postgres_UnregisteredEventName_IsDeadLettered_WithoutLoadingTheType() => UnregisteredEventNameIsDeadLettered("postgres");

    private static async Task UnregisteredEventNameIsDeadLettered(string provider)
    {
        await using var database = await OutboxDatabase.CreateAsync(provider);
        var services = database.CreateServices();
        var hostile = await InsertRowAsync(services, typeof(System.Diagnostics.Process).AssemblyQualifiedName!, "{}");
        var renamed = await InsertRowAsync(services, typeof(SecretEvent).FullName!, "{}");

        Assert.Equal(2, await OutboxDatabase.DrainAsync(services));

        var rows = (await database.RowsAsync()).ToDictionary(row => row.EventId);
        foreach (var id in new[] { hostile, renamed })
        {
            Assert.Equal(OutboxEventStatus.DeadLettered, rows[id].Status);
            Assert.Contains("is not registered", rows[id].LastError, StringComparison.Ordinal);
        }

        Assert.Empty(database.Log.Deliveries);
    }

    [Fact]
    public async Task UnreadablePayload_IsDeadLetteredImmediately()
    {
        await using var database = await OutboxDatabase.CreateAsync("sqlite");
        var services = database.CreateServices();
        var id = await InsertRowAsync(services, "Tests.WidgetCreated", "not json");

        await OutboxDatabase.DrainAsync(services);

        var row = Assert.Single(await database.RowsAsync(), item => item.EventId == id);
        Assert.Equal(OutboxEventStatus.DeadLettered, row.Status);
        Assert.Equal(0, row.RetryCount);
        Assert.Contains("cannot be read", row.LastError, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AllowedEventWithoutHandler_IsMarkedProcessed()
    {
        await using var database = await OutboxDatabase.CreateAsync("sqlite");
        var services = database.CreateServices(options => options.AddEvent<SecretEvent>());
        var id = await InsertRowAsync(services, typeof(SecretEvent).FullName!, "{}");

        await OutboxDatabase.DrainAsync(services);

        Assert.Equal(OutboxEventStatus.Processed, Assert.Single(await database.RowsAsync(), row => row.EventId == id).Status);
    }

    // ---- Retry, backoff and dead-lettering -----------------------------------------------------------------------

    [Fact]
    public Task Sqlite_FailingHandler_IsRetriedWithExponentialBackoff_ThenSucceeds() => FailingHandler_IsRetriedWithExponentialBackoff_ThenSucceedsCore("sqlite");

    [DatabaseFact(DatabaseProvider.SqlServer)]
    public Task SqlServer_FailingHandler_IsRetriedWithExponentialBackoff_ThenSucceeds() => FailingHandler_IsRetriedWithExponentialBackoff_ThenSucceedsCore("sqlserver");

    [DatabaseFact(DatabaseProvider.PostgreSql)]
    public Task Postgres_FailingHandler_IsRetriedWithExponentialBackoff_ThenSucceeds() => FailingHandler_IsRetriedWithExponentialBackoff_ThenSucceedsCore("postgres");

    private static async Task FailingHandler_IsRetriedWithExponentialBackoff_ThenSucceedsCore(string provider)
    {
        await using var database = await OutboxDatabase.CreateAsync(provider);
        var clock = Clock();
        var services = database.CreateServices(timeProvider: clock);
        var id = (await OutboxDatabase.SaveWidgetsAsync(services, 1)).Single();
        database.Log.FailuresRemaining = 2;

        await OutboxDatabase.DrainAsync(services);
        var row = Assert.Single(await database.RowsAsync());
        Assert.Equal((OutboxEventStatus.Pending, 1), (row.Status, row.RetryCount));
        Assert.Equal(clock.GetUtcNow().UtcDateTime.AddSeconds(10), row.NextAttemptOn, TimeSpan.FromSeconds(1));
        Assert.Contains("Simulated handler failure", row.LastError, StringComparison.Ordinal);

        // Not due yet.
        Assert.Equal(0, await OutboxDatabase.DrainAsync(services));

        clock.Advance(TimeSpan.FromSeconds(10));
        await OutboxDatabase.DrainAsync(services);
        row = Assert.Single(await database.RowsAsync());
        Assert.Equal(2, row.RetryCount);
        Assert.Equal(clock.GetUtcNow().UtcDateTime.AddSeconds(20), row.NextAttemptOn, TimeSpan.FromSeconds(1));

        clock.Advance(TimeSpan.FromSeconds(20));
        await OutboxDatabase.DrainAsync(services);
        row = Assert.Single(await database.RowsAsync());
        Assert.Equal(OutboxEventStatus.Processed, row.Status);
        Assert.Null(row.LastError);

        var delivery = Assert.Single(database.Log.Deliveries);
        Assert.Equal(id, delivery.Context.EventId);
        Assert.Equal(3, delivery.Context.Attempt);
    }

    [Fact]
    public async Task FailingHandler_IsDeadLetteredAfterMaxAttempts()
    {
        await using var database = await OutboxDatabase.CreateAsync("sqlite");
        var clock = Clock();
        var services = database.CreateServices(options => options.MaxAttempts = 2, clock);
        await OutboxDatabase.SaveWidgetsAsync(services, 1);
        database.Log.FailuresRemaining = 100;

        await OutboxDatabase.DrainAsync(services);
        clock.Advance(TimeSpan.FromMinutes(1));
        await OutboxDatabase.DrainAsync(services);

        var row = Assert.Single(await database.RowsAsync());
        Assert.Equal((OutboxEventStatus.DeadLettered, 2), (row.Status, row.RetryCount));

        clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(0, await OutboxDatabase.DrainAsync(services));
    }

    // ---- Leases ---------------------------------------------------------------------------------------------------

    [Fact]
    public Task Sqlite_RowLeasedByACrashedInstance_IsTakenOverAfterTheLeaseExpires() => RowLeasedByACrashedInstance_IsTakenOverAfterTheLeaseExpiresCore("sqlite");

    [DatabaseFact(DatabaseProvider.SqlServer)]
    public Task SqlServer_RowLeasedByACrashedInstance_IsTakenOverAfterTheLeaseExpires() => RowLeasedByACrashedInstance_IsTakenOverAfterTheLeaseExpiresCore("sqlserver");

    [DatabaseFact(DatabaseProvider.PostgreSql)]
    public Task Postgres_RowLeasedByACrashedInstance_IsTakenOverAfterTheLeaseExpires() => RowLeasedByACrashedInstance_IsTakenOverAfterTheLeaseExpiresCore("postgres");

    private static async Task RowLeasedByACrashedInstance_IsTakenOverAfterTheLeaseExpiresCore(string provider)
    {
        await using var database = await OutboxDatabase.CreateAsync(provider);
        var clock = Clock();
        var services = database.CreateServices(options => options.LeaseDuration = TimeSpan.FromMinutes(5), clock);
        var id = (await OutboxDatabase.SaveWidgetsAsync(services, 1)).Single();

        // Simulate an instance that claimed the row and died before acknowledging it.
        await using (var scope = services.CreateAsyncScope())
        {
            var lockedUntil = clock.GetUtcNow().UtcDateTime.AddMinutes(5);
            await scope.ServiceProvider.GetRequiredService<TestDbContext>().OutBoxEventItems
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(row => row.LockId, Guid.NewGuid())
                    .SetProperty(row => row.LockedUntil, lockedUntil));
        }

        Assert.Equal(0, await OutboxDatabase.DrainAsync(services));

        clock.Advance(TimeSpan.FromMinutes(6));
        Assert.Equal(1, await OutboxDatabase.DrainAsync(services));
        Assert.Equal(1, database.Log.CountByEventId[id]);
    }

    // ---- Retention ------------------------------------------------------------------------------------------------

    [Fact]
    public Task Sqlite_ProcessedRowsPastRetention_AreDeleted_DeadLettersAreKept() => ProcessedRowsPastRetention_AreDeleted_DeadLettersAreKeptCore("sqlite");

    [DatabaseFact(DatabaseProvider.SqlServer)]
    public Task SqlServer_ProcessedRowsPastRetention_AreDeleted_DeadLettersAreKept() => ProcessedRowsPastRetention_AreDeleted_DeadLettersAreKeptCore("sqlserver");

    [DatabaseFact(DatabaseProvider.PostgreSql)]
    public Task Postgres_ProcessedRowsPastRetention_AreDeleted_DeadLettersAreKept() => ProcessedRowsPastRetention_AreDeleted_DeadLettersAreKeptCore("postgres");

    private static async Task ProcessedRowsPastRetention_AreDeleted_DeadLettersAreKeptCore(string provider)
    {
        await using var database = await OutboxDatabase.CreateAsync(provider);
        var clock = Clock();
        var services = database.CreateServices(options => options.RetentionPeriod = TimeSpan.FromDays(7), clock);
        await OutboxDatabase.SaveWidgetsAsync(services, 3);
        var deadLetter = await InsertRowAsync(services, "Unknown.Event", "{}");
        await OutboxDatabase.DrainAsync(services);

        await using var scope = services.CreateAsyncScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<OutboxDispatcher>();
        Assert.Equal(0, await dispatcher.DeleteProcessedAsync());

        clock.Advance(TimeSpan.FromDays(8));
        Assert.Equal(3, await dispatcher.DeleteProcessedAsync());
        Assert.Equal(deadLetter, Assert.Single(await database.RowsAsync()).EventId);
    }

    // ---- The hosted BackgroundService -----------------------------------------------------------------------------

    [Fact]
    public async Task HostedProcessor_DeliversInTheBackground_AndARestartDoesNotRedeliver()
    {
        await using var database = await OutboxDatabase.CreateAsync("sqlite");
        var ids = await RunHostedAsync(database, saveCount: 5, expectedTotal: 5);

        // Restart: a new host on the same database delivers only the new event.
        await RunHostedAsync(database, saveCount: 1, expectedTotal: 6);

        Assert.Equal(6, database.Log.CountByEventId.Count);
        Assert.All(database.Log.CountByEventId.Values, count => Assert.Equal(1, count));
        Assert.Equal(5, ids.Count);
    }

    private static async Task<IReadOnlyList<Guid>> RunHostedAsync(OutboxDatabase database, int saveCount, int expectedTotal)
    {
        var services = database.CreateServices(options => options.PollingInterval = TimeSpan.FromMilliseconds(50));
        var hosted = services.GetServices<IHostedService>().ToList();
        Assert.Single(hosted, service => service is OutboxProcessor);

        foreach (var service in hosted)
        {
            await service.StartAsync(CancellationToken.None);
        }

        var ids = await OutboxDatabase.SaveWidgetsAsync(services, saveCount);
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (database.Log.CountByEventId.Count < expectedTotal && DateTime.UtcNow < deadline)
        {
            await Task.Delay(25);
        }

        await Task.Delay(200); // would expose a duplicate delivery
        foreach (var service in hosted)
        {
            await service.StopAsync(CancellationToken.None);
        }

        Assert.Equal(expectedTotal, database.Log.Deliveries.Count);
        return ids;
    }

    // ---- Registration ---------------------------------------------------------------------------------------------

    [Fact]
    public void InvalidOptions_FailValidation()
    {
        var services = new ServiceCollection();
        services.AddOutboxProcessor(options => options.BatchSize = 0);
        using var provider = services.BuildServiceProvider();

        var exception = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<OutboxOptions>>().Value);
        Assert.Contains("BatchSize", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Registry_UsesTheAttributeNameOrFullName_AndRejectsDuplicateNames()
    {
        Assert.Equal("Tests.WidgetCreated", OutboxEventTypeRegistry.NameOf(typeof(WidgetCreated)));
        Assert.Equal(typeof(SecretEvent).FullName, OutboxEventTypeRegistry.NameOf(typeof(SecretEvent)));

        var registry = new OutboxEventTypeRegistry([typeof(WidgetCreated), typeof(WidgetCreated)]);
        Assert.True(registry.TryResolve("Tests.WidgetCreated", out var type));
        Assert.Equal(typeof(WidgetCreated), type);
        Assert.False(registry.TryResolve(typeof(WidgetCreated).AssemblyQualifiedName!, out _));

        Assert.Throws<InvalidOperationException>(() => new OutboxEventTypeRegistry([typeof(WidgetCreated), typeof(DuplicateNameEvent)]));
    }

    [Fact]
    public void AddEventsFrom_AllowsEveryConcreteDomainEventOfTheAssembly()
    {
        var options = new OutboxOptions().AddEventsFrom(typeof(WidgetCreated).Assembly);

        Assert.Contains(typeof(WidgetCreated), options.EventTypes);
        Assert.Contains(typeof(SecretEvent), options.EventTypes);
        Assert.DoesNotContain(typeof(Poshteh.Core.Domain.DomainEvent), options.EventTypes);
    }

    [Fact]
    public void ApplicationServiceScanning_RegistersOutboxHandlers()
    {
        var services = new ServiceCollection();
        services.AddPoshtehHandlersFrom(typeof(RecordingWidgetHandler).Assembly);

        Assert.Contains(services, descriptor =>
            descriptor.ServiceType == typeof(IOutboxEventHandler<WidgetCreated>) && descriptor.ImplementationType == typeof(RecordingWidgetHandler));
    }

    private static async Task<Guid> InsertRowAsync(IServiceProvider services, string eventTypeName, string payload)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        var row = new OutBoxEventItem
        {
            EventId = Guid.NewGuid(),
            OccurredByUserId = "test",
            OccurredOn = DateTime.UtcNow,
            AggregateId = "1",
            AggregateName = "Test",
            AggregateTypeName = "Test",
            EventName = "Test",
            EventTypeName = eventTypeName,
            EventPayload = payload,
            Status = OutboxEventStatus.Pending,
            NextAttemptOn = DateTime.UtcNow
        };
        db.OutBoxEventItems.Add(row);
        await db.SaveChangesAsync();
        return row.EventId;
    }

    [Poshteh.Core.Domain.DomainEventName("Tests.WidgetCreated")]
    private sealed class DuplicateNameEvent : Poshteh.Core.Domain.DomainEvent;
}
