using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Poshteh.Identities.Domain.Accesses;

namespace Poshteh.Identities.Infrastructure.Persistence.Configurations;

internal sealed class AccessConfiguration : IEntityTypeConfiguration<Access>
{
    public void Configure(EntityTypeBuilder<Access> builder)
    {
        builder.ToTable("Accesses");
        builder.HasKey(access => access.Id);
        builder.Property(access => access.Key).HasMaxLength(200).IsRequired();
        builder.HasIndex(access => access.Key).IsUnique();
        builder.Property(access => access.Title).HasMaxLength(200).IsRequired();
        builder.Property(access => access.Source).HasMaxLength(200);
        builder.Property(access => access.HttpMethod).HasMaxLength(10).IsRequired();
        builder.Property(access => access.RoutePattern).HasMaxLength(400).IsRequired();
        builder.Property(access => access.Mode).HasConversion<byte>();
        builder.HasIndex(access => new { access.HttpMethod, access.RoutePattern });
    }
}
