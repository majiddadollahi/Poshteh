using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Poshteh.Core.ApplicationService.Behaviors;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.Domain;
using Poshteh.Infra.Data.Sql.Command.DBContexts;
using Poshteh.Infra.Data.Sql.Command.Shared;

namespace Poshteh.Core.ApplicationService.Tests.Behaviors;

public sealed class UnitOfWorkRollbackTests
{
    [Fact]
    public async Task FailedThenSuccessfulCommand_InOneScope_DoesNotPersistFailedChanges()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<TestDbContext>().UseSqlite(connection).Options;
        await using var dbContext = new TestDbContext(options);
        await dbContext.Database.EnsureCreatedAsync();
        var unitOfWork = new UnitOfWork(dbContext);
        var services = new ServiceCollection().AddSingleton<IUnitOfWork>(unitOfWork).BuildServiceProvider();
        var behavior = new TransactionBehavior<TestCommand, Unit>(services);

        var failed = await behavior.Handle(new TestCommand(), () =>
        {
            dbContext.Records.Add(new TestRecord { Name = "failed" });
            return Task.FromResult(Result.Failure<Unit>(new Error("Command.Failed")));
        });
        var succeeded = await behavior.Handle(new TestCommand(), () =>
        {
            dbContext.Records.Add(new TestRecord { Name = "succeeded" });
            return Task.FromResult(Result.Success(Unit.Value));
        });

        Assert.True(failed.IsFailure);
        Assert.True(succeeded.IsSuccess);
        Assert.Equal(["succeeded"], await dbContext.Records.AsNoTracking().Select(record => record.Name).ToListAsync());
    }

    private sealed record TestCommand : ICommand;

    private sealed class TestDbContext(DbContextOptions<TestDbContext> options) : BaseCommandDbContext(options)
    {
        public DbSet<TestRecord> Records => Set<TestRecord>();
    }

    private sealed class TestRecord
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }
}
