using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Poshteh.Identities.Domain.Features;

namespace Poshteh.Identities.Infrastructure.Persistence.Configurations;

internal sealed class FeatureAccessConfiguration : IEntityTypeConfiguration<FeatureAccess>
{
    public void Configure(EntityTypeBuilder<FeatureAccess> builder)
    {
        builder.ToTable("FeatureAccesses");
        builder.HasKey(link => new { link.FeatureId, link.AccessId });

        builder.HasOne(link => link.Feature)
            .WithMany(feature => feature.FeatureAccesses)
            .HasForeignKey(link => link.FeatureId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(link => link.Access)
            .WithMany(access => access.FeatureAccesses)
            .HasForeignKey(link => link.AccessId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
