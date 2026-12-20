using HRTDB.Domain.Enums;
using HRTDB.Entities.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HRTDB.Entities.Configurations;

internal sealed class MedicationLogConfiguration : IEntityTypeConfiguration<MedicationLog>
{
    public void Configure(EntityTypeBuilder<MedicationLog> builder)
    {
        builder.ToTable("MedicationLogs", table =>
        {
            table.HasCheckConstraint("CK_EventDose", """
                CASE EventType
                    WHEN 'Administration' THEN Route NOT IN ('TransdermalPatch', 'Implant')
                        AND (IsDoseUnknown OR (Dose IS NOT NULL AND CAST(Dose AS REAL) > 0
                            AND DoseUnit IS NOT NULL AND DoseUnit NOT IN ('Patch', 'Implant')))
                        AND StartEventId IS NULL
                    WHEN 'PatchApplied' THEN Route = 'TransdermalPatch' AND StartEventId IS NULL
                        AND DoseUnit IS 'Patch' AND Dose IS NOT NULL AND CAST(Dose AS REAL) = 1
                    WHEN 'ImplantInserted' THEN Route = 'Implant' AND StartEventId IS NULL
                        AND DoseUnit IS 'Implant' AND Dose IS NOT NULL AND CAST(Dose AS REAL) = 1
                    WHEN 'PatchRemoved' THEN StartType IS 'PatchApplied' AND Route = 'TransdermalPatch' AND StartEventId IS NOT NULL
                    WHEN 'ImplantRemoved' THEN StartType IS 'ImplantInserted' AND Route = 'Implant' AND StartEventId IS NOT NULL
                    ELSE 0
                END
                """);
            table.HasCheckConstraint("CK_UnknownDose", """
                NOT IsDoseUnknown OR (EventType = 'Administration' AND NOT IsDoseEstimated
                    AND Dose IS NULL AND DoseUnit IS NULL AND CompoundMassMg IS NULL AND ActiveEquivalentMg IS NULL)
                """);
            table.HasCheckConstraint("CK_Removal", """
                StartEventId IS NULL OR
                (StartEventId <> Id AND Dose IS NULL AND DoseUnit IS NULL AND NOT IsDoseEstimated
                 AND CompoundMassMg IS NULL AND ActiveEquivalentMg IS NULL)
                """);
            table.HasCheckConstraint("CK_AdministrationDetails", """
                (PatchReleaseMcgPerDay IS NULL OR (EventType = 'PatchApplied' AND CAST(PatchReleaseMcgPerDay AS REAL) > 0))
                AND (PlannedWearHours IS NULL OR (EventType = 'PatchApplied' AND CAST(PlannedWearHours AS REAL) > 0))
                AND (GelAreaCm2 IS NULL OR (Route = 'TransdermalGel' AND CAST(GelAreaCm2 AS REAL) > 0))
                AND (GelWashAfterHours IS NULL OR (Route = 'TransdermalGel' AND CAST(GelWashAfterHours AS REAL) >= 0))
                AND (SublingualDurationMinutes IS NULL OR (Route = 'Sublingual' AND CAST(SublingualDurationMinutes AS REAL) >= 0))
                AND (CompoundMassMg IS NULL OR CAST(CompoundMassMg AS REAL) > 0)
                AND (ActiveEquivalentMg IS NULL OR CAST(ActiveEquivalentMg AS REAL) > 0)
                """);
        });
        builder.Property(l => l.EventType).HasConversion<string>();

        // Include the expected event type so a removal can only target its own kind of start.
        builder.Property(l => l.StartType).HasConversion<string>();
        builder.HasOne(l => l.StartEvent)
               .WithOne(l => l.RemovalEvent)
               .HasForeignKey<MedicationLog>("StartEventId", "MedicationId", "StartType")
               .HasPrincipalKey<MedicationLog>(l => new { l.Id, l.MedicationId, l.EventType })
               .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(l => l.StartEventId).IsUnique();
        builder.HasIndex(l => new { l.SourceApp, l.ExternalId }).IsUnique();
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
