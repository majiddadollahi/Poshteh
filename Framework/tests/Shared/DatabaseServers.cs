using System.Collections.Concurrent;
using System.Diagnostics;
using DotNet.Testcontainers.Containers;
using Testcontainers.MsSql;
using Testcontainers.PostgreSql;

namespace Poshteh.Testing;

public enum DatabaseProvider
{
    SqlServer,
    PostgreSql
}

/// <summary>
/// Real database servers for the tests. A connection string in the environment wins (CI service containers, a local
/// server): <c>POSHTEH_SQL</c> (or <c>POSHTEH_IDENTITIES_SQL</c>) for SQL Server and <c>POSHTEH_POSTGRES</c> for
/// PostgreSQL. Otherwise one Testcontainers container per provider is started on first use and shared by the whole
/// run (Testcontainers removes it when the process exits). Each test creates and drops its own database on it.
/// </summary>
public static class DatabaseServers
{
    /// <summary>Set to <c>1</c> in CI: a missing server then fails the tests instead of skipping them.</summary>
    public const string RequireVariable = "POSHTEH_REQUIRE_DATABASES";

    public const string SqlServerImage = "mcr.microsoft.com/mssql/server:2022-latest";
    public const string PostgreSqlImage = "postgres:18";

    private static readonly ConcurrentDictionary<DatabaseProvider, Lazy<Task<string>>> Servers = new();
    private static readonly Lazy<bool> DockerAvailable = new(ProbeDocker);

    public static bool Required => Environment.GetEnvironmentVariable(RequireVariable) == "1";

    public static string? ConfiguredConnectionString(DatabaseProvider provider) => provider switch
    {
        DatabaseProvider.SqlServer => Environment.GetEnvironmentVariable("POSHTEH_SQL") is { Length: > 0 } sql
            ? sql
            : NullIfEmpty(Environment.GetEnvironmentVariable("POSHTEH_IDENTITIES_SQL")),
        DatabaseProvider.PostgreSql => NullIfEmpty(Environment.GetEnvironmentVariable("POSHTEH_POSTGRES")),
        _ => throw new ArgumentOutOfRangeException(nameof(provider))
    };

    /// <summary>Why the tests of <paramref name="provider"/> cannot run here, or <see langword="null"/> when they can (or must).</summary>
    public static string? SkipReason(DatabaseProvider provider)
    {
        if (Required || ConfiguredConnectionString(provider) is not null || DockerAvailable.Value)
        {
            return null;
        }

        var variable = provider == DatabaseProvider.SqlServer ? "POSHTEH_SQL" : "POSHTEH_POSTGRES";
        return $"No {provider} server: start Docker (Testcontainers) or set {variable} to a connection string without a database.";
    }

    /// <summary>Server-level connection string (no database); the caller picks a fresh database name.</summary>
    public static Task<string> GetServerConnectionStringAsync(DatabaseProvider provider) =>
        Servers.GetOrAdd(provider, key => new Lazy<Task<string>>(() => StartAsync(key))).Value;

    private static async Task<string> StartAsync(DatabaseProvider provider)
    {
        if (ConfiguredConnectionString(provider) is { } configured)
        {
            return configured;
        }

        IDatabaseContainer container = provider == DatabaseProvider.SqlServer
            ? new MsSqlBuilder(SqlServerImage).Build()
            : new PostgreSqlBuilder(PostgreSqlImage).Build();

        await container.StartAsync();
        return container.GetConnectionString();
    }

    private static bool ProbeDocker()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("docker", "info --format {{.OSType}}")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            });

            if (process is null || !process.WaitForExit(TimeSpan.FromSeconds(15)))
            {
                return false;
            }

            return process.ExitCode == 0 && process.StandardOutput.ReadToEnd().Trim() == "linux";
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false; // docker CLI not installed
        }
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}

/// <summary>A fact that runs against a real server of the given provider, and is skipped (visibly) when none is available.</summary>
public sealed class DatabaseFactAttribute : FactAttribute
{
    public DatabaseFactAttribute(DatabaseProvider provider)
    {
        Skip = DatabaseServers.SkipReason(provider);
    }
}
