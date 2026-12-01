using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Domain.Accesses;
using Poshteh.Identities.Domain.Features;
using Poshteh.Identities.Domain.Roles;
using Poshteh.Identities.Domain.Users;

namespace Poshteh.Identities.Infrastructure.Persistence;

/// <summary>
/// The module's own context in the <c>identity</c> schema, independent of the host's
/// <c>BaseCommandDbContext</c>/<c>IUnitOfWork</c>. Not part of the module's stable API.
/// </summary>
internal sealed class IdentitiesDbContext(DbContextOptions<IdentitiesDbContext> options)
    : IdentityDbContext<User, Role, long, UserClaim, UserRole, UserLogin, RoleClaim, UserToken>(options)
{
    public const string Schema = "identity";
    public const string MigrationsHistoryTable = "__EFMigrationsHistory";

    public DbSet<Feature> Features => Set<Feature>();

    public DbSet<Access> Accesses => Set<Access>();

    public DbSet<RoleFeature> RoleFeatures => Set<RoleFeature>();

    public DbSet<FeatureAccess> FeatureAccesses => Set<FeatureAccess>();

    public DbSet<AccessStamp> AccessStamps => Set<AccessStamp>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.HasDefaultSchema(Schema);
        builder.ApplyConfigurationsFromAssembly(typeof(IdentitiesDbContext).Assembly);
    }
}
