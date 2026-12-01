using Microsoft.EntityFrameworkCore;
using Poshteh.Infra.Data.Sql.Command.DBContexts;
using Poshteh.Sample.Ordering.Domain;
using Poshteh.Shared.Kernel.Time;
using Poshteh.Shared.Kernel.Users;

namespace Poshteh.Sample.Ordering.Infrastructure;

public sealed class OrderingDbContext(
    DbContextOptions<OrderingDbContext> options,
    IClock clock,
    ICurrentUser currentUser) : BaseCommandDbContext(options, clock, currentUser)
{
    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfiguration(new OrderConfiguration());
    }
}
