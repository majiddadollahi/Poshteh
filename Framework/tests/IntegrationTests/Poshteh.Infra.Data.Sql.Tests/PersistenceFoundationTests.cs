using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Poshteh.Core.Contract;
using Poshteh.Core.Domain;
using Poshteh.Infra.Data.Sql.Command.DBContexts;
using Poshteh.Infra.Data.Sql.Command.DependencyInjection;
using Poshteh.Infra.Data.Sql.Query.DBContexts;
using Poshteh.Infra.Data.Sql.Query.Repositories;
using Poshteh.Shared.Kernel.Time;
using Poshteh.Shared.Kernel.Users;

namespace Poshteh.Infra.Data.Sql.Tests;

public sealed class PersistenceFoundationTests
{
    [Fact]
    public Task Sqlite_SavingAggregate_AppliesAuditValuesAndKeepsHashStable() => SavingAggregateAppliesAuditValues("sqlite");

    [DatabaseFact(DatabaseProvider.SqlServer)]
    public Task SqlServer_SavingAggregate_AppliesAuditValuesAndKeepsHashStable() => SavingAggregateAppliesAuditValues("sqlserver");

    [DatabaseFact(DatabaseProvider.PostgreSql)]
    public Task Postgres_SavingAggregate_AppliesAuditValuesAndKeepsHashStable() => SavingAggregateAppliesAuditValues("postgres");

    private static async Task SavingAggregateAppliesAuditValues(string providerName)
    {
        var (configure, databasePath) = await DatabaseAsync(providerName);
        try
        {
            var clock = new MutableClock(new DateTimeOffset(2026, 11, 13, 8, 30, 0, TimeSpan.Zero));
            await using var provider = CreateProvider(configure, clock, new FixedCurrentUser("user-42"));
            await using var scope = provider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PersistenceDbContext>();
            await db.Database.EnsureCreatedAsync();

            var aggregate = PersistenceAggregate.Create("first");
            var entities = new HashSet<PersistenceAggregate> { aggregate };
            var transientHash = aggregate.GetHashCode();
            db.Aggregates.Add(aggregate);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync();

            Assert.True(aggregate.Id > 0);
            Assert.Equal(transientHash, aggregate.GetHashCode());
            Assert.Contains(aggregate, entities);
            Assert.Equal(clock.UtcNow.UtcDateTime, aggregate.CreatedDate);
            Assert.Equal("user-42", aggregate.CreatedBy);
            Assert.Null(aggregate.UpdateDate);
            Assert.NotNull(aggregate.RowVersion);
            var outbox = await db.OutBoxEventItems.SingleAsync();
            Assert.Equal(clock.UtcNow.UtcDateTime, outbox.OccurredOn);
            Assert.Equal(clock.UtcNow.UtcDateTime, outbox.NextAttemptOn);
            Assert.Equal("user-42", outbox.OccurredByUserId);

            clock.UtcNow = clock.UtcNow.AddMinutes(5);
            aggregate.Rename("updated");
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync();

            Assert.Equal(clock.UtcNow.UtcDateTime, aggregate.UpdateDate);
            Assert.Equal("user-42", aggregate.ModifiedBy);
        }
        finally
        {
            await DropAsync(configure, databasePath);
        }
    }

    [Fact]
    public Task Sqlite_TwoConcurrentUpdates_SecondCommitRaisesConcurrencyConflict() => TwoConcurrentUpdatesConflict("sqlite");

    [DatabaseFact(DatabaseProvider.SqlServer)]
    public Task SqlServer_TwoConcurrentUpdates_SecondCommitRaisesConcurrencyConflict() => TwoConcurrentUpdatesConflict("sqlserver");

    [DatabaseFact(DatabaseProvider.PostgreSql)]
    public Task Postgres_TwoConcurrentUpdates_SecondCommitRaisesConcurrencyConflict() => TwoConcurrentUpdatesConflict("postgres");

    private static async Task TwoConcurrentUpdatesConflict(string providerName)
    {
        var (configure, databasePath) = await DatabaseAsync(providerName);
        try
        {
            var clock = new MutableClock(new DateTimeOffset(2026, 11, 13, 8, 30, 0, TimeSpan.Zero));
            await using var provider = CreateProvider(configure, clock, new FixedCurrentUser("editor"));

            long id;
            await using (var seedScope = provider.CreateAsyncScope())
            {
                var seedDb = seedScope.ServiceProvider.GetRequiredService<PersistenceDbContext>();
                await seedDb.Database.EnsureCreatedAsync();
                var aggregate = PersistenceAggregate.Create("original");
                seedDb.Add(aggregate);
                await seedScope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync();
                id = aggregate.Id;
            }

            await using var firstScope = provider.CreateAsyncScope();
            await using var secondScope = provider.CreateAsyncScope();
            var firstDb = firstScope.ServiceProvider.GetRequiredService<PersistenceDbContext>();
            var secondDb = secondScope.ServiceProvider.GetRequiredService<PersistenceDbContext>();
            var first = await firstDb.Aggregates.SingleAsync(item => item.Id == id);
            var second = await secondDb.Aggregates.SingleAsync(item => item.Id == id);

            first.Rename("first update");
            second.Rename("second update");
            await firstScope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync();

            var exception = await Assert.ThrowsAsync<ConcurrencyException>(() =>
                secondScope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync());

            Assert.IsType<DbUpdateConcurrencyException>(exception.InnerException);
            Assert.Equal(ErrorType.Conflict, Error.ConcurrencyConflict.Type);
        }
        finally
        {
            await DropAsync(configure, databasePath);
        }
    }

    [Fact]
    public async Task ReadRepository_ReturnsBoundedPages()
    {
        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ReadDbContext>().UseSqlite(connection).Options;
        await using var db = new ReadDbContext(options);
        await db.Database.EnsureCreatedAsync();
        db.Models.AddRange(Enumerable.Range(1, 550).Select(index => new ReadModel { Id = index, Name = $"item-{index}" }));
        await db.SaveChangesAsync();
        var repository = new ReadRepository<ReadModel>(db);

#pragma warning disable CS0618
        var defaultPage = await repository.ListAsync();
#pragma warning restore CS0618
        var secondPage = await repository.ListAsync(100, 25);

        Assert.Equal(IReadRepository<ReadModel>.DefaultPageSize, defaultPage.Count);
        Assert.Equal(25, secondPage.Count);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repository.ListAsync(0, 501));
    }

    private static ServiceProvider CreateProvider(Action<DbContextOptionsBuilder> configure, IClock clock, ICurrentUser currentUser)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(clock);
        services.AddSingleton(currentUser);
        services.AddSqlCommandPersistence<PersistenceDbContext>(configure);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    /// <summary>A fresh database: a temporary SQLite file, or a new database on the shared SQL Server / PostgreSQL server.</summary>
    private static async Task<(Action<DbContextOptionsBuilder> Configure, string? SqliteFile)> DatabaseAsync(string provider)
    {
        if (provider == "sqlite")
        {
            var file = TemporaryDatabasePath();
            return (options => options.UseSqlite($"Data Source={file};Pooling=False"), file);
        }

        var server = provider == "sqlserver" ? DatabaseProvider.SqlServer : DatabaseProvider.PostgreSql;
        return (await TestDatabases.NewDatabaseAsync(server, "poshteh_persistence"), null);
    }

    private static async Task DropAsync(Action<DbContextOptionsBuilder> configure, string? sqliteFile)
    {
        if (sqliteFile is not null)
        {
            File.Delete(sqliteFile);
            return;
        }

        await using var provider = CreateProvider(configure, new MutableClock(DateTimeOffset.UtcNow), new FixedCurrentUser("cleanup"));
        await using var scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<PersistenceDbContext>().Database.EnsureDeletedAsync();
    }

    private static string TemporaryDatabasePath() =>
        Path.Combine(Path.GetTempPath(), $"poshteh-persistence-{Guid.NewGuid():N}.db");

    private sealed class MutableClock(DateTimeOffset utcNow) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = utcNow;
        public DateTimeOffset Now => UtcNow;
    }

    private sealed class FixedCurrentUser(string userId) : ICurrentUser
    {
        public string UserId { get; } = userId;
    }

    private sealed class PersistenceDbContext(
        DbContextOptions<PersistenceDbContext> options,
        IClock clock,
        ICurrentUser currentUser) : BaseCommandDbContext(options, clock, currentUser)
    {
        public DbSet<PersistenceAggregate> Aggregates => Set<PersistenceAggregate>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<PersistenceAggregate>(builder =>
            {
                builder.ToTable("PersistenceAggregates");
                builder.HasKey(item => item.Id);
                builder.Property(item => item.Name).HasMaxLength(100);
            });
        }
    }

    private sealed class PersistenceAggregate : AggregateRoot
    {
        private PersistenceAggregate()
        {
        }

        private PersistenceAggregate(string name)
        {
            Name = name;
            AddDomainEvent(new PersistenceCreated());
        }

        public string Name { get; private set; } = string.Empty;

        public static PersistenceAggregate Create(string name) => new(name);

        public void Rename(string name) => Name = name;
    }

    private sealed class PersistenceCreated : IDomainEvent
    {
        public DateTime OccurredOn => default;
    }

    private sealed class ReadDbContext(DbContextOptions<ReadDbContext> options) : BaseQueryDbContext(options)
    {
        public DbSet<ReadModel> Models => Set<ReadModel>();
    }

    private sealed class ReadModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }
}
