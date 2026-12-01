using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Poshteh.Core.Contract;
using Poshteh.Infra.Data.Sql.Query.DBContexts;
using Poshteh.Infra.Data.Sql.Query.DependencyInjection;

namespace Poshteh.Infra.Data.Sql.Tests;

public sealed class QueryPersistenceTests
{
    [Fact]
    public async Task Registration_ResolvesTheReadRepository_ThatReadsWithoutTracking()
    {
        var file = Path.Combine(Path.GetTempPath(), $"poshteh-query-{Guid.NewGuid():N}.db");
        try
        {
            var services = new ServiceCollection();
            services.AddSqlQueryPersistence<CatalogReadDbContext>(options => options.UseSqlite($"Data Source={file};Pooling=False"));
            await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
            await using var scope = provider.CreateAsyncScope();

            var db = scope.ServiceProvider.GetRequiredService<CatalogReadDbContext>();
            await db.Database.EnsureCreatedAsync();
            db.Products.Add(new ProductReadModel { Id = 7, Name = "Pen" });
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            Assert.Same(db, scope.ServiceProvider.GetRequiredService<BaseQueryDbContext>());
            var repository = scope.ServiceProvider.GetRequiredService<IReadRepository<ProductReadModel>>();

            Assert.Equal("Pen", (await repository.GetByIdAsync(7))!.Name);
            Assert.Null(await repository.GetByIdAsync(8));
            Assert.Single(await repository.ListAsync(0, 10));
            Assert.Equal(QueryTrackingBehavior.NoTracking, db.ChangeTracker.QueryTrackingBehavior);
            Assert.Single(await repository.Query().ToListAsync());
            Assert.Empty(db.ChangeTracker.Entries());
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Theory]
    [InlineData("sqlserver")]
    [InlineData("postgres")]
    public void ProviderShortcuts_ConfigureTheProvider(string providerName)
    {
        var services = new ServiceCollection();
        if (providerName == "sqlserver")
        {
            services.AddSqlServerQueryPersistence<CatalogReadDbContext>("Server=.;Database=Catalog;TrustServerCertificate=true");
        }
        else
        {
            services.AddPostgresQueryPersistence<CatalogReadDbContext>("Host=localhost;Database=catalog");
        }

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogReadDbContext>();

        Assert.Equal(providerName == "sqlserver" ? "Microsoft.EntityFrameworkCore.SqlServer" : "Npgsql.EntityFrameworkCore.PostgreSQL", db.Database.ProviderName);
    }

    private sealed class CatalogReadDbContext(DbContextOptions<CatalogReadDbContext> options) : BaseQueryDbContext(options)
    {
        public DbSet<ProductReadModel> Products => Set<ProductReadModel>();
    }

    public sealed class ProductReadModel
    {
        public long Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }
}
