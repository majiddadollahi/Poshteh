using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Design;

/// <summary>
/// Builds the context for <c>dotnet ef migrations add</c>. Adding a migration never connects to a database;
/// set <c>POSHTEH_IDENTITIES_DESIGN_CONNECTION</c> only for commands that do (e.g. <c>database update</c>).
/// </summary>
internal sealed class IdentitiesDesignTimeDbContextFactory : IDesignTimeDbContextFactory<IdentitiesDbContext>
{
    public IdentitiesDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("POSHTEH_IDENTITIES_DESIGN_CONNECTION")
            ?? "Server=localhost;Database=PoshtehIdentitiesDesign;Integrated Security=true;TrustServerCertificate=true";

        var options = new DbContextOptionsBuilder<IdentitiesDbContext>()
            .UseSqlServer(connectionString, sql => sql
                .MigrationsAssembly(typeof(IdentitiesDbContext).Assembly.GetName().Name)
                .MigrationsHistoryTable(IdentitiesDbContext.MigrationsHistoryTable, IdentitiesDbContext.Schema))
            .Options;

        return new IdentitiesDbContext(options);
    }
}
