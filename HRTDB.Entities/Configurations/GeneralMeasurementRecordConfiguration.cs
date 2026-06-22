using HRTDB.Domain.Enums;
using HRTDB.Entities.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HRTDB.Entities.Configurations;

internal sealed class GeneralMeasurementRecordConfiguration
    : IEntityTypeConfiguration<GeneralMeasurementRecord>
{
    public void Configure(EntityTypeBuilder<GeneralMeasurementRecord> builder)
    {
        builder.ToTable("GeneralMeasurementRecords");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Type)
               .HasConversion<string>()
               .HasMaxLength(50);

        builder.Property(r => r.Value)
               .HasPrecision(18, 6);

        builder.Property(r => r.Unit)
               .HasConversion<string>()
               .HasMaxLength(50);

        builder.Property(r => r.Notes)
               .HasMaxLength(2000);

        builder.HasIndex(r => r.Date);
        builder.HasIndex(r => r.Type);
    }
}
