using Microsoft.EntityFrameworkCore;
using Poshteh.Infra.Data.Sql.Command.DBContexts;
using Poshteh.Shared.Kernel.Time;
using Poshteh.Shared.Kernel.Users;
using PoshtehStarter.Core.Domain.Ordering;
using PoshtehStarter.Infra.Data.Sql.Command.Configurations;

namespace PoshtehStarter.Infra.Data.Sql.Command.DBContexts;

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
