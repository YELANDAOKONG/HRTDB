using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using HRTDB.Domain.Models;

namespace HRTDB.Entities.Configurations;

internal sealed class LabItemConfiguration : IEntityTypeConfiguration<LabItem>
{
    public void Configure(EntityTypeBuilder<LabItem> builder)
    {
        builder.ToTable("LabItems", table => table.HasCheckConstraint("CK_LabResult",
            "(Value IS NOT NULL AND (Unit IS NOT NULL OR length(trim(coalesce(ReportedUnit, ''))) > 0)) " +
            "OR (Value IS NULL AND length(trim(coalesce(ReportedValue, ''))) > 0)"));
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
