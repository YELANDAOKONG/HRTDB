using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using HRTDB.Entities.Encryption.Entities;

namespace HRTDB.Entities.Encryption.Configurations;

internal sealed class MedicationLogConfiguration : IEntityTypeConfiguration<MedicationLog>
{
    public void Configure(EntityTypeBuilder<MedicationLog> builder)
    {
        // Dose and status rules are evaluated by MedicationLog.ValidateDetails before encryption.
        builder.ToTable("MedicationLogs", table =>
        {
            table.HasCheckConstraint("CK_ScheduledDose", "(PlanDoseId IS NULL) = (ScheduledAt IS NULL)");
            table.HasCheckConstraint("CK_Removal", "StartEventId IS NULL OR StartEventId <> Id");
            table.HasCheckConstraint("CK_InventoryLotUsage", "InventoryLotId IS NULL OR MedicationId IS NOT NULL");
        });
        builder.OwnsOne(l => l.Administration).ConfigureDetails();
        builder.Navigation(l => l.Administration).IsRequired();
        builder.OwnsOne(l => l.PlannedDose).ConfigureDose("ScheduledDoseDefinitions");
        builder.OwnsMany(l => l.EstimationInputs, inputs =>
        {
            inputs.ToTable("DoseEstimationInputs");
            inputs.WithOwner().HasForeignKey("OwnerId");
            inputs.Property<Guid>("Id").ValueGeneratedOnAdd();
            inputs.HasKey("OwnerId", "Id");
            inputs.HasIndex("OwnerId", "AlgorithmId", "Name").IsUnique();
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
