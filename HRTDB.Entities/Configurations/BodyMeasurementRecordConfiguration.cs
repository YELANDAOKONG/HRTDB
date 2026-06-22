using HRTDB.Domain.Enums;
using HRTDB.Entities.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HRTDB.Entities.Configurations;

internal sealed class BodyMeasurementRecordConfiguration
    : IEntityTypeConfiguration<BodyMeasurementRecord>
{
    public void Configure(EntityTypeBuilder<BodyMeasurementRecord> builder)
    {
        builder.ToTable("BodyMeasurementRecords");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Height)
               .HasPrecision(8, 2);

        builder.Property(r => r.HeightUnit)
               .HasConversion<string>()
               .HasMaxLength(50);

        builder.Property(r => r.Weight)
               .HasPrecision(8, 2);

        builder.Property(r => r.WeightUnit)
               .HasConversion<string>()
               .HasMaxLength(50);

        builder.Property(r => r.Notes)
               .HasMaxLength(2000);

        builder.HasIndex(r => r.Date);
    }
}
