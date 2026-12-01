using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Poshteh.Identities.Domain;

namespace Poshteh.Identities.Infrastructure.Persistence.Configurations;

internal sealed class AccessStampConfiguration : IEntityTypeConfiguration<AccessStamp>
{
    public void Configure(EntityTypeBuilder<AccessStamp> builder)
    {
        builder.ToTable("AccessStamps");
        builder.HasKey(stamp => stamp.Id);
        builder.Property(stamp => stamp.Id).ValueGeneratedNever();
        builder.HasData(new AccessStamp { Id = AccessStamp.SingletonId, Version = 0 });
    }
}
