using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Poshteh.Infra.Data.Sql.Tests;

public static class TestDatabases
{
    /// <summary>
    /// EF Core options for a brand-new database on the shared server (see <see cref="DatabaseServers"/>);
    /// <c>EnsureCreated</c> creates it and <c>EnsureDeleted</c> drops it.
    /// </summary>
    public static async Task<Action<DbContextOptionsBuilder>> NewDatabaseAsync(DatabaseProvider provider, string prefix)
    {
        var server = await DatabaseServers.GetServerConnectionStringAsync(provider);
        var name = $"{prefix}_{Guid.NewGuid():N}"[..Math.Min(prefix.Length + 13, 60)].ToLowerInvariant();

        if (provider == DatabaseProvider.SqlServer)
        {
            var connection = new SqlConnectionStringBuilder(server) { InitialCatalog = name }.ConnectionString;
            return options => options.UseSqlServer(connection);
        }

        var npgsql = new NpgsqlConnectionStringBuilder(server) { Database = name }.ConnectionString;
        return options => options.UseNpgsql(npgsql);
    }
}
