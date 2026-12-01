using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Poshteh.Identities.Domain.Features;

namespace Poshteh.Identities.Infrastructure.Persistence.Configurations;

internal sealed class FeatureConfiguration : IEntityTypeConfiguration<Feature>
{
    public void Configure(EntityTypeBuilder<Feature> builder)
    {
        builder.ToTable("Features");
        builder.HasKey(feature => feature.Id);
        builder.Property(feature => feature.Key).HasMaxLength(200).IsRequired();
        builder.HasIndex(feature => feature.Key).IsUnique();
        builder.Property(feature => feature.Title).HasMaxLength(200).IsRequired();
        builder.Property(feature => feature.Source).HasMaxLength(200);

        builder.HasOne(feature => feature.Parent)
            .WithMany(feature => feature.Children)
            .HasForeignKey(feature => feature.ParentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
