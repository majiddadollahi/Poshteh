using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Poshteh.Identities.Domain.Features;

namespace Poshteh.Identities.Infrastructure.Persistence.Configurations;

internal sealed class RoleFeatureConfiguration : IEntityTypeConfiguration<RoleFeature>
{
    public void Configure(EntityTypeBuilder<RoleFeature> builder)
    {
        builder.ToTable("RoleFeatures");
        builder.HasKey(link => new { link.RoleId, link.FeatureId });

        builder.HasOne(link => link.Role)
            .WithMany(role => role.RoleFeatures)
            .HasForeignKey(link => link.RoleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(link => link.Feature)
            .WithMany(feature => feature.RoleFeatures)
            .HasForeignKey(link => link.FeatureId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
