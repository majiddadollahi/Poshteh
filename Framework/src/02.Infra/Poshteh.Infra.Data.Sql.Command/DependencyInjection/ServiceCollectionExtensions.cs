using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;
using Poshteh.Core.Contract;
using Poshteh.Core.Contract.Outbox;
using Poshteh.Core.Domain;
using Poshteh.Infra.Data.Sql.Command.DBContexts;
using Poshteh.Infra.Data.Sql.Command.Interceptors;
using Poshteh.Infra.Data.Sql.Command.Outbox;
using Poshteh.Infra.Data.Sql.Command.Shared;
using Poshteh.Shared.Kernel.Time;
using Poshteh.Shared.Kernel.Users;

namespace Poshteh.Infra.Data.Sql.Command.DependencyInjection;

/// <summary>
/// Wires the SQL command-side persistence implementation into a composition root.
/// The concrete <typeparamref name="TContext"/> — the application's own <see cref="BaseCommandDbContext"/>
/// subclass, with its aggregate <c>DbSet</c>s and entity configurations — is supplied by the caller;
/// this package only owns the framework-level pieces (Outbox table, Unit of Work, generic repository).
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Provider-agnostic registration: the caller configures <typeparamref name="TContext"/> directly
    /// (e.g. <c>options => options.UseSqlite(...)</c>), so any EF Core relational provider works here.
    /// </summary>
    public static IServiceCollection AddSqlCommandPersistence<TContext>(
        this IServiceCollection services,
        Action<DbContextOptionsBuilder> configureDbContext)
        where TContext : BaseCommandDbContext
    {
        services.TryAddSingleton<IClock, SystemClock>();
        services.TryAddScoped<ICurrentUser, SystemCurrentUser>();
        services.TryAddScoped<AuditingSaveChangesInterceptor>();
        services.AddDbContext<TContext>((serviceProvider, options) =>
        {
            configureDbContext(options);
            options.AddInterceptors(serviceProvider.GetRequiredService<AuditingSaveChangesInterceptor>());
        });
        services.AddScoped<BaseCommandDbContext>(sp => sp.GetRequiredService<TContext>());

        services.AddScoped<IUnitOfWork, UnitOfWork>();

        // ICommandRepository<T> is intentionally not registered as an open generic here: CommandRepository<T>
        // is abstract (a reusable base, not a resolvable implementation) — each aggregate registers its own
        // concrete subclass, e.g. services.AddScoped<ICommandRepository<Order>, OrderCommandRepository>().

        return services;
    }

    /// <summary>
    /// Adds the background <see cref="OutboxProcessor"/> that delivers Outbox rows to <see cref="IOutboxEventHandler{TEvent}"/>s
    /// (at least once, with retries, dead-lettering and cleanup). Requires <see cref="AddSqlCommandPersistence{TContext}"/>.
    /// List the domain assemblies with <see cref="OutboxOptions.AddEventsFrom"/>: only their event types (plus those of
    /// registered handlers) can be read back. Run it in the web host or in a separate worker; several instances may run.
    /// Calling it again only applies <paramref name="configure"/>.
    /// </summary>
    public static IServiceCollection AddOutboxProcessor(this IServiceCollection services, Action<OutboxOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var builder = services.AddOptions<OutboxOptions>();
        if (configure is not null)
        {
            builder.Configure(configure);
        }

        builder.ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<OutboxOptions>, OutboxOptionsValidator>());
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<OutboxDispatcher>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, OutboxProcessor>());

        // The allowlist: configured event types plus the event type of every registered IOutboxEventHandler<T>
        // (read when the registry is first resolved, so handlers registered after this call are included too).
        services.TryAddSingleton(provider => new OutboxEventTypeRegistry(
            provider.GetRequiredService<IOptions<OutboxOptions>>().Value.EventTypes.Concat(
                services
                    .Where(descriptor => descriptor.ServiceType.IsConstructedGenericType &&
                                         descriptor.ServiceType.GetGenericTypeDefinition() == typeof(IOutboxEventHandler<>))
                    .Select(descriptor => descriptor.ServiceType.GetGenericArguments()[0]))));

        return services;
    }

    /// <summary>Convenience wrapper over <see cref="AddSqlCommandPersistence{TContext}"/> for SQL Server.</summary>
    public static IServiceCollection AddSqlServerCommandPersistence<TContext>(
        this IServiceCollection services,
        string connectionString,
        Action<SqlServerDbContextOptionsBuilder>? configureSqlServer = null)
        where TContext : BaseCommandDbContext =>
        services.AddSqlCommandPersistence<TContext>(options =>
            options.UseSqlServer(connectionString, configureSqlServer));

    /// <summary>Convenience wrapper over <see cref="AddSqlCommandPersistence{TContext}"/> for PostgreSQL.</summary>
    public static IServiceCollection AddPostgresCommandPersistence<TContext>(
        this IServiceCollection services,
        string connectionString,
        Action<NpgsqlDbContextOptionsBuilder>? configureNpgsql = null)
        where TContext : BaseCommandDbContext =>
        services.AddSqlCommandPersistence<TContext>(options =>
            options.UseNpgsql(connectionString, configureNpgsql));
}
