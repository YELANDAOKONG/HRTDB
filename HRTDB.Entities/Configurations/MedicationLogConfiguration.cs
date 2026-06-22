using HRTDB.Domain.Enums;
using HRTDB.Entities.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HRTDB.Entities.Configurations;

internal sealed class MedicationLogConfiguration : IEntityTypeConfiguration<MedicationLog>
{
    public void Configure(EntityTypeBuilder<MedicationLog> builder)
    {
        builder.ToTable("MedicationLogs");
        builder.HasKey(l => l.Id);

        builder.Property(l => l.DoseUnit)
               .HasConversion<string>()
               .HasMaxLength(64);

        builder.Property(l => l.Route)
               .HasConversion<string>()
               .HasMaxLength(64);

        builder.Property(l => l.Notes)
               .HasMaxLength(4096);

        // Index for time-series queries (most recent logs first).
        builder.HasIndex(l => l.Date);
        builder.HasIndex(l => l.MedicationId);
    }
}
