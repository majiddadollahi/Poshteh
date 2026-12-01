using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Poshteh.Core.Domain;
using Poshteh.Shared.Kernel.Time;
using Poshteh.Shared.Kernel.Users;

namespace Poshteh.Infra.Data.Sql.Command.Interceptors;

/// <summary>
/// Applies audit metadata immediately before EF Core writes tracked entities. For providers without a
/// native rowversion (SQLite/PostgreSQL), it also rotates the aggregate concurrency token.
/// </summary>
public sealed class AuditingSaveChangesInterceptor(IClock clock, ICurrentUser currentUser) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        ApplyChanges(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ApplyChanges(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void ApplyChanges(DbContext? dbContext)
    {
        if (dbContext is null)
        {
            return;
        }

        var now = clock.UtcNow.UtcDateTime;
        var userId = string.IsNullOrWhiteSpace(currentUser.UserId) ? "system" : currentUser.UserId.Trim();

        foreach (var entry in dbContext.ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Property(nameof(BaseEntity.CreatedDate)).CurrentValue = now;
                entry.Property(nameof(BaseEntity.CreatedBy)).CurrentValue = userId;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Property(nameof(BaseEntity.UpdateDate)).CurrentValue = now;
                entry.Property(nameof(BaseEntity.ModifiedBy)).CurrentValue = userId;
            }
        }

        if (dbContext.Database.IsSqlServer())
        {
            return;
        }

        foreach (var entry in dbContext.ChangeTracker.Entries<AggregateRoot>()
                     .Where(entry => entry.State is EntityState.Added or EntityState.Modified))
        {
            entry.Property(nameof(AggregateRoot.RowVersion)).CurrentValue = Guid.NewGuid().ToByteArray();
        }
    }
}
