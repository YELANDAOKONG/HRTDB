using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using HRTDB.Entities.Entities;

namespace HRTDB.Entities.Configurations;

internal sealed class MedicationLogConfiguration : IEntityTypeConfiguration<MedicationLog>
{
    public void Configure(EntityTypeBuilder<MedicationLog> builder)
    {
        builder.ToTable("MedicationLogs", table =>
        {
            table.HasCheckConstraint("CK_EventDose", """
                CASE WHEN Status IN ('Missed', 'Skipped', 'Deferred', 'Cancelled') THEN
                    EventType = 'Administration' AND StartEventId IS NULL AND SnapshotName IS NULL
                    AND Dose IS NULL AND DoseUnit IS NULL AND NOT IsDoseEstimated AND NOT IsDoseUnknown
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
                ((PlanDoseId IS NULL) = (ScheduledAt IS NULL))
                AND ((Status = 'Deferred' AND DeferredUntil IS NOT NULL)
                    OR (Status <> 'Deferred' AND DeferredUntil IS NULL))
                AND (Status <> 'Completed' OR (StartEventId IS NULL) = (SnapshotName IS NOT NULL))
                """);
            table.HasCheckConstraint("CK_MedicationSource", $"""
                (MedicationId IS NOT NULL OR
                    ((Status = 'Completed' OR PlanDoseId IS NOT NULL) AND NOT IsDoseUnknown))
                AND (PlanDoseId IS NULL OR PlanMedicationKey IS coalesce(MedicationId, '{Guid.Empty:D}'))
                AND CASE WHEN EventType IN ('PatchApplied', 'PatchRemoved', 'ImplantInserted', 'ImplantRemoved')
                    THEN {nameof(MedicationLog.DeviceMedicationId)} IS coalesce(MedicationId, '{Guid.Empty:D}')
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
            table.HasCheckConstraint("CK_AdministrationDetails", DoseConfiguration.DetailConstraint + """
                 AND ((EventType IN ('Administration', 'PatchApplied', 'ImplantInserted') AND Status = 'Completed')
                     OR (SiteRegion IS NULL AND GelAreaCm2 IS NULL AND GelWashAfterHours IS NULL AND CoApplied IS NULL
                         AND SublingualDurationMinutes IS NULL AND PatchReleaseMcgPerDay IS NULL AND PlannedWearHours IS NULL))
                """);
            table.HasCheckConstraint("CK_Weight", "BodyWeightKg IS NULL OR CAST(BodyWeightKg AS REAL) > 0");
        });
        builder.OwnsOne(l => l.Administration).ConfigureDetails();
        builder.Navigation(l => l.Administration).IsRequired();
        builder.OwnsOne(l => l.PlannedDose).ConfigureDose("ScheduledDoseDefinitions");
        builder.OwnsMany(l => l.EstimationInputs, inputs =>
        {
            inputs.ToTable("DoseEstimationInputs");
            inputs.WithOwner().HasForeignKey("OwnerId");
            inputs.HasKey("OwnerId", "AlgorithmId", "Name");
        });
        builder.HasProfile();
        builder.Property(l => l.Status).HasConversion<string>();
        builder.OwnsOne(l => l.Snapshot, snapshot =>
        {
            snapshot.WithOwner().HasForeignKey("OwnerId");
            snapshot.Property(s => s.GenericName).HasColumnName("SnapshotName").IsRequired();
            snapshot.Property(s => s.Unit).HasConversion<string>();
            snapshot.OwnsOne(s => s.Formulation).ConfigureFormulation("DoseSnapshot");
            snapshot.OwnsMany(s => s.Ingredients, items =>
            {
                items.ToTable("DoseIngredientAmounts");
                items.WithOwner().HasForeignKey("OwnerId");
                items.Property<int>("Position").ValueGeneratedNever();
                items.HasKey("OwnerId", "Position");
                items.OwnsOne(i => i.Conversion).WithOwner().HasForeignKey("OwnerId", "Position");
            });
            snapshot.Navigation(s => s.Ingredients).HasField("_ingredients").UsePropertyAccessMode(PropertyAccessMode.Field);
        });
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
