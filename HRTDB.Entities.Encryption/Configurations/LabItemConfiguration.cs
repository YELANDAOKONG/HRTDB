using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using HRTDB.Domain.Models;

namespace HRTDB.Entities.Encryption.Configurations;

internal sealed class LabItemConfiguration : IEntityTypeConfiguration<LabItem>
{
    public void Configure(EntityTypeBuilder<LabItem> builder)
    {
        builder.ToTable("LabItems");
        builder.HasKey(i => i.Id);
        builder.Property<Guid>(ProfileOwnership.ProfileId).ValueGeneratedNever();

        builder.Property(i => i.Value)
               .HasPrecision(18, 6);

        builder.Property(i => i.Unit)
               .HasConversion<string>()
               .HasMaxLength(64);

        builder.Property(i => i.RefRangeLow)
               .HasPrecision(18, 6);

        builder.Property(i => i.RefRangeHigh)
               .HasPrecision(18, 6);

        builder.Property(i => i.Notes)
               .HasMaxLength(4096);
    }
}
