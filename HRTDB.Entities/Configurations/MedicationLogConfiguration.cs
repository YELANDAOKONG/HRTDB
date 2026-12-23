using HRTDB.Domain;
using Newtonsoft.Json;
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
                CASE WHEN Status IN ('Missed', 'Skipped', 'Deferred', 'Cancelled') THEN
                    EventType = 'Administration' AND StartEventId IS NULL AND Snapshot IS NULL
                    AND Dose IS NULL AND DoseUnit IS NULL AND NOT IsDoseEstimated AND NOT IsDoseUnknown
                    AND AdministrationSite IS NULL AND GelAreaCm2 IS NULL AND GelWashAfterHours IS NULL
                    AND SublingualDurationMinutes IS NULL
                WHEN Status = 'Completed' THEN CASE EventType
                    WHEN 'Administration' THEN Route NOT IN ('TransdermalPatch', 'Implant')
                        AND (IsDoseUnknown OR (Dose IS NOT NULL AND CAST(Dose AS REAL) > 0
                            AND DoseUnit IS NOT NULL AND DoseUnit NOT IN ('Patch', 'Implant'))
                            OR (MedicationId IS NULL AND Dose IS NULL AND DoseUnit IS NULL))
                        AND StartEventId IS NULL
                    WHEN 'PatchApplied' THEN Route = 'TransdermalPatch' AND StartEventId IS NULL
                        AND DoseUnit IS 'Patch' AND Dose IS NOT NULL AND CAST(Dose AS REAL) = 1
                    WHEN 'ImplantInserted' THEN Route = 'Implant' AND StartEventId IS NULL
                        AND DoseUnit IS 'Implant' AND Dose IS NOT NULL AND CAST(Dose AS REAL) = 1
                    WHEN 'PatchRemoved' THEN StartType IS 'PatchApplied' AND Route = 'TransdermalPatch' AND StartEventId IS NOT NULL
                    WHEN 'ImplantRemoved' THEN StartType IS 'ImplantInserted' AND Route = 'Implant' AND StartEventId IS NOT NULL
                    ELSE 0
                END ELSE 0 END
                """);
            table.HasCheckConstraint("CK_ScheduledDose", """
                ((ScheduledDose IS NULL AND ScheduledDoseUnit IS NULL) OR
                    (ScheduledDose IS NOT NULL AND CAST(ScheduledDose AS REAL) > 0 AND ScheduledDoseUnit IS NOT NULL))
                AND ((Status = 'Deferred' AND DeferredUntil IS NOT NULL)
                    OR (Status <> 'Deferred' AND DeferredUntil IS NULL))
                AND (Status <> 'Completed' OR (StartEventId IS NULL) = (Snapshot IS NOT NULL))
                """);
            table.HasCheckConstraint("CK_MedicationSource", $"""
                (MedicationId IS NOT NULL OR
                    (Status = 'Completed' AND EventType = 'Administration' AND PlanDoseId IS NULL AND NOT IsDoseUnknown))
                AND CASE WHEN EventType IN ('PatchApplied', 'PatchRemoved', 'ImplantInserted', 'ImplantRemoved')
                    THEN {nameof(MedicationLog.DeviceMedicationId)} IS MedicationId
                    ELSE {nameof(MedicationLog.DeviceMedicationId)} = '{Guid.Empty:D}' END
                """);
            table.HasCheckConstraint("CK_InventoryLotUsage", """
                InventoryLotId IS NULL OR (MedicationId IS NOT NULL AND Status = 'Completed'
                    AND EventType IN ('Administration', 'PatchApplied', 'ImplantInserted'))
                """);
            table.HasCheckConstraint("CK_UnknownDose", """
                NOT IsDoseUnknown OR (EventType = 'Administration' AND NOT IsDoseEstimated
                    AND Dose IS NULL AND DoseUnit IS NULL)
                """);
            table.HasCheckConstraint("CK_Removal", """
                StartEventId IS NULL OR
                (StartEventId <> Id AND Dose IS NULL AND DoseUnit IS NULL AND NOT IsDoseEstimated)
                """);
            table.HasCheckConstraint("CK_AdministrationDetails", """
                (PatchReleaseMcgPerDay IS NULL OR (EventType = 'PatchApplied' AND CAST(PatchReleaseMcgPerDay AS REAL) > 0))
                AND (PlannedWearHours IS NULL OR (EventType = 'PatchApplied' AND CAST(PlannedWearHours AS REAL) > 0))
                AND (GelAreaCm2 IS NULL OR (Route = 'TransdermalGel' AND CAST(GelAreaCm2 AS REAL) > 0))
                AND (GelWashAfterHours IS NULL OR (Route = 'TransdermalGel' AND CAST(GelWashAfterHours AS REAL) >= 0))
                AND (SublingualDurationMinutes IS NULL OR (Route = 'Sublingual' AND CAST(SublingualDurationMinutes AS REAL) > 0))
                AND (Status <> 'Completed' OR Route <> 'TransdermalGel'
                    OR length(trim(coalesce(AdministrationSite, ''), char(9,10,11,12,13,32))) > 0)
                AND (Status <> 'Completed' OR Route <> 'Sublingual' OR SublingualDurationMinutes IS NOT NULL)
                """);
        });
        builder.HasProfile();
        builder.Property(l => l.Status).HasConversion<string>();
        builder.Property(l => l.ScheduledDoseUnit).HasConversion<string>();
        builder.Property(l => l.Snapshot).HasConversion(
            value => JsonConvert.SerializeObject(value, HrtDbSerializationSettings.Default),
            json => JsonConvert.DeserializeObject<Domain.Models.DoseSnapshot>(json, HrtDbSerializationSettings.Default));
        builder.Property(l => l.EventType).HasConversion<string>();

        // Relationship fixup must use the setter to keep the device key in sync.
        builder.Property(l => l.MedicationId).UsePropertyAccessMode(PropertyAccessMode.PreferFieldDuringConstruction);

        // The device key keeps paired events on the same product without requiring a product on ordinary logs.
        builder.Property(l => l.DeviceMedicationId).ValueGeneratedNever();
        builder.Property(l => l.StartType).HasConversion<string>();
        builder.HasOne(l => l.StartEvent)
               .WithOne(l => l.RemovalEvent)
               .HasForeignKey<MedicationLog>(l => new { l.StartEventId, l.ProfileId, l.DeviceMedicationId, l.StartType })
               .HasPrincipalKey<MedicationLog>(l => new { l.Id, l.ProfileId, l.DeviceMedicationId, l.EventType })
               .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(l => l.StartEventId).IsUnique();
        builder.HasIndex(l => new { l.ProfileId, l.SourceApp, l.ExternalId }).IsUnique();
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
        builder.HasIndex(l => new { l.ProfileId, l.Date });
        builder.HasIndex(l => l.MedicationId);
    }
}
