using HRTDB.Domain.Enums;
using HRTDB.Entities.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HRTDB.Entities.Configurations;

internal sealed class LabItemConfiguration : IEntityTypeConfiguration<LabItem>
{
    public void Configure(EntityTypeBuilder<LabItem> builder)
    {
        builder.ToTable("LabItems");
        builder.HasKey(i => i.Id);

        builder.Property(i => i.Value)
               .HasPrecision(18, 6);

        builder.Property(i => i.Unit)
               .HasConversion<string>()
               .HasMaxLength(50);

        builder.Property(i => i.RefRangeLow)
               .HasPrecision(18, 6);

        builder.Property(i => i.RefRangeHigh)
               .HasPrecision(18, 6);

        builder.Property(i => i.Notes)
               .HasMaxLength(2000);
    }
}
