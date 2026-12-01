using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Poshteh.Core.Domain;
using Poshteh.Infra.Data.Sql.Command.DependencyInjection;
using Poshteh.Infra.Data.Sql.Command.Outbox;

namespace Poshteh.Infra.Data.Sql.Tests;

/// <summary>One throw-away database (SQLite file or SQL Server) and a way to build application instances on it.</summary>
public sealed class OutboxDatabase : IAsyncDisposable
{
    private readonly Action<DbContextOptionsBuilder> _configure;
    private readonly List<ServiceProvider> _providers = [];
    private readonly string? _sqliteFile;

    private OutboxDatabase(Action<DbContextOptionsBuilder> configure, string? sqliteFile)
    {
        _configure = configure;
        _sqliteFile = sqliteFile;
    }

    public DeliveryLog Log { get; } = new();

    public static async Task<OutboxDatabase> CreateAsync(string provider)
    {
        OutboxDatabase database;
        if (provider == "sqlite")
        {
            var file = Path.Combine(Path.GetTempPath(), "poshteh-outbox-" + Guid.NewGuid().ToString("N") + ".db");
            database = new OutboxDatabase(options => options.UseSqlite($"Data Source={file};Pooling=False;Default Timeout=60"), file);
        }
        else
        {
            var server = provider == "sqlserver" ? DatabaseProvider.SqlServer : DatabaseProvider.PostgreSql;
            database = new OutboxDatabase(await TestDatabases.NewDatabaseAsync(server, "poshteh_outbox"), null);
        }

        await using var scope = database.CreateServices().CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<TestDbContext>().Database.EnsureCreatedAsync();
        return database;
    }

    /// <summary>A new "application instance": its own container, sharing the database and <see cref="Log"/>.</summary>
    public ServiceProvider CreateServices(Action<OutboxOptions>? configure = null, TimeProvider? timeProvider = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Log);
        if (timeProvider is not null)
        {
            services.AddSingleton(timeProvider);
        }

        services.AddSqlCommandPersistence<TestDbContext>(_configure);
        services.AddScoped<Poshteh.Core.Contract.Outbox.IOutboxEventHandler<WidgetCreated>, RecordingWidgetHandler>();
        services.AddOutboxProcessor(options =>
        {
            options.BaseRetryDelay = TimeSpan.FromSeconds(10);
            options.MaxRetryDelay = TimeSpan.FromMinutes(5);
            configure?.Invoke(options);
        });

        var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        _providers.Add(provider);
        return provider;
    }

    public static async Task<IReadOnlyList<Guid>> SaveWidgetsAsync(IServiceProvider services, int count)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        for (var index = 0; index < count; index++)
        {
            db.Widgets.Add(Widget.Create("widget-" + index));
        }

        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync();
        return await db.OutBoxEventItems.AsNoTracking().Select(item => item.EventId).ToListAsync();
    }

    /// <summary>Runs dispatcher rounds until nothing is due. Returns the number of rows claimed in total.</summary>
    public static async Task<int> DrainAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        var total = 0;
        while (true)
        {
            await using var scope = services.CreateAsyncScope();
            var claimed = await scope.ServiceProvider.GetRequiredService<OutboxDispatcher>().ProcessBatchAsync(cancellationToken);
            if (claimed == 0)
            {
                return total;
            }

            total += claimed;
        }
    }

    public async Task<List<OutBoxEventItem>> RowsAsync()
    {
        await using var scope = CreateServices().CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<TestDbContext>().OutBoxEventItems.AsNoTracking().ToListAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_sqliteFile is null)
        {
            await using var scope = CreateServices().CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<TestDbContext>().Database.EnsureDeletedAsync();
        }

        foreach (var provider in _providers)
        {
            await provider.DisposeAsync();
        }

        if (_sqliteFile is not null)
        {
            File.Delete(_sqliteFile);
        }
    }
}
