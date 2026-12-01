namespace Poshteh.Identities.IntegrationTests;

/// <summary>
/// A fact that runs against SQL Server: <c>POSHTEH_IDENTITIES_SQL</c> / <c>POSHTEH_SQL</c> when set, otherwise a
/// Testcontainers container. Skipped (visibly) when neither is available, unless <c>POSHTEH_REQUIRE_DATABASES=1</c>.
/// </summary>
public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        Skip = DatabaseServers.SkipReason(DatabaseProvider.SqlServer);
    }
}
