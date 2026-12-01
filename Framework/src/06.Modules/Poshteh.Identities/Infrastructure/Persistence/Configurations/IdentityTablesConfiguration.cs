using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Poshteh.Identities.Domain.Roles;
using Poshteh.Identities.Domain.Users;

namespace Poshteh.Identities.Infrastructure.Persistence.Configurations;

/// <summary>Short table names for the standard ASP.NET Core Identity tables (instead of <c>AspNet*</c>).</summary>
internal sealed class IdentityTablesConfiguration :
    IEntityTypeConfiguration<UserRole>,
    IEntityTypeConfiguration<UserClaim>,
    IEntityTypeConfiguration<UserLogin>,
    IEntityTypeConfiguration<UserToken>,
    IEntityTypeConfiguration<RoleClaim>
{
    public void Configure(EntityTypeBuilder<UserRole> builder) => builder.ToTable("UserRoles");

    public void Configure(EntityTypeBuilder<UserClaim> builder) => builder.ToTable("UserClaims");

    public void Configure(EntityTypeBuilder<UserLogin> builder) => builder.ToTable("UserLogins");

    public void Configure(EntityTypeBuilder<UserToken> builder) => builder.ToTable("UserTokens");

    public void Configure(EntityTypeBuilder<RoleClaim> builder) => builder.ToTable("RoleClaims");
}
