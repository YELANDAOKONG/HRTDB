using Microsoft.EntityFrameworkCore;

using InventoryLot = HRTDB.Entities.Encryption.Entities.InventoryLot;
using HRTDB.Domain.Models;
using MedicationLogEntity = HRTDB.Entities.Encryption.Entities.MedicationLog;

namespace HRTDB.Entities.Encryption.Configurations;

internal static class TrackingConfiguration
{
    public static void ConfigureTracking(this ModelBuilder builder)
    {
        var plans = builder.Entity<MedicationPlan>();
        plans.HasProfile();
        var doses = builder.Entity<PlanDose>();
        doses.Property<Guid>(ProfileOwnership.ProfileId).ValueGeneratedNever();
        plans.HasMany(p => p.Doses).WithOne().HasForeignKey(nameof(PlanDose.PlanId), ProfileOwnership.ProfileId)
            .HasPrincipalKey(p => new { p.Id, p.ProfileId });
        plans.Navigation(p => p.Doses).AutoInclude();

        doses.Property<Guid>("MedicationKey").ValueGeneratedNever();
        doses.OwnsOne(d => d.Dose).ConfigureDose("PlanDoseDefinitions");
        doses.Navigation(d => d.Dose).IsRequired();
        doses.Property(d => d.Recurrence).HasConversion<string>();
        var templates = builder.Entity<MedicationTemplate>();
        templates.HasProfile();
        templates.OwnsOne(t => t.Dose).ConfigureDose("TemplateDoseDefinitions");
        templates.Navigation(t => t.Dose).IsRequired();
        doses.Property(d => d.Weekdays).HasConversion(EnumList<DayOfWeek>.Converter, EnumList<DayOfWeek>.Comparer);

        var logs = builder.Entity<MedicationLogEntity>();
        logs.Property<Guid>("PlanMedicationKey").ValueGeneratedNever();
        logs.HasOne<PlanDose>().WithMany()
            .HasForeignKey(nameof(MedicationLogEntity.PlanDoseId), ProfileOwnership.ProfileId, "PlanMedicationKey")
            .HasPrincipalKey(nameof(PlanDose.Id), ProfileOwnership.ProfileId, "MedicationKey")
            .OnDelete(DeleteBehavior.Restrict);
        logs.HasIndex(l => new { l.PlanDoseId, l.ScheduledAt }).IsUnique();

        var lots = builder.Entity<InventoryLot>();
        lots.HasProfile();
        lots.HasOne<Medication>().WithMany().HasForeignKey(l => new { l.MedicationId, l.ProfileId })
            .HasPrincipalKey(m => new { m.Id, m.ProfileId }).OnDelete(DeleteBehavior.Restrict);
        logs.HasOne<InventoryLot>().WithMany()
            .HasForeignKey(l => new { l.InventoryLotId, l.ProfileId, l.MedicationId })
            .HasPrincipalKey(l => new { l.Id, l.ProfileId, l.MedicationId })
            .OnDelete(DeleteBehavior.Restrict);
        lots.Property(l => l.Unit).HasConversion<string>();
        lots.OwnsMany(l => l.Entries, entries =>
        {
            entries.ToTable("StockEntries");
            entries.WithOwner().HasForeignKey("OwnerId");
            entries.HasKey("OwnerId", "Id");
            entries.HasIndex("OwnerId", "Position").IsUnique();
        });
        lots.HasIndex(l => new { l.MedicationId, l.ExpiresOn });

        var medicalEvents = builder.Entity<MedicalEvent>();
        medicalEvents.HasProfile();
        medicalEvents.Property(e => e.Type).HasConversion<string>();
        builder.Entity<JournalRecord>().HasProfile();
        var milestones = builder.Entity<Milestone>();
        milestones.HasProfile();
        milestones.HasIndex(m => new { m.ProfileId, m.Date });
        var definitions = builder.Entity<SymptomDefinition>();
        definitions.HasProfile();
        definitions.HasIndex(d => new { d.ProfileId, d.Name }).IsUnique();
        var symptoms = builder.Entity<SymptomRecord>();
        symptoms.HasProfile();
        symptoms.HasOne<SymptomDefinition>().WithMany().HasForeignKey(s => new { s.SymptomDefinitionId, s.ProfileId })
            .HasPrincipalKey(d => new { d.Id, d.ProfileId }).OnDelete(DeleteBehavior.Restrict);
        // SET NULL must clear the optional journal link without clearing the symptom's owner.
        symptoms.Property<Guid?>(ProfileOwnership.JournalProfileId);
        symptoms.HasOne<JournalRecord>().WithMany().HasForeignKey(nameof(SymptomRecord.JournalRecordId), ProfileOwnership.JournalProfileId)
            .HasPrincipalKey(j => new { j.Id, j.ProfileId }).OnDelete(DeleteBehavior.SetNull);
        symptoms.ToTable(table => table.HasCheckConstraint("CK_JournalScope", """
            (JournalRecordId IS NULL AND JournalProfileId IS NULL) OR
            (JournalRecordId IS NOT NULL AND JournalProfileId IS ProfileId)
            """));

        var files = builder.Entity<Attachment>();
        files.ToTable("Attachments", t => t.HasCheckConstraint("CK_Attachment", """
            (LabReportId IS NOT NULL) + (MedicationId IS NOT NULL) +
            (MedicalEventId IS NOT NULL) + (JournalRecordId IS NOT NULL) = 1 AND length(Content) > 0
            """));
        files.HasOne<LabReport>().WithMany().HasForeignKey(f => f.LabReportId).OnDelete(DeleteBehavior.Restrict);
        files.HasOne<Medication>().WithMany().HasForeignKey(f => f.MedicationId).OnDelete(DeleteBehavior.Restrict);
        files.HasOne<MedicalEvent>().WithMany().HasForeignKey(f => f.MedicalEventId).OnDelete(DeleteBehavior.Restrict);
        files.HasOne<JournalRecord>().WithMany().HasForeignKey(f => f.JournalRecordId).OnDelete(DeleteBehavior.Restrict);

        var models = builder.Entity<PersonalPkModel>();
        models.HasProfile();
        models.HasScopedMarker();
        models.HasIndex(m => new { m.SeriesId, m.Revision }).IsUnique();

        var preferences = builder.Entity<EstimationPreference>();
        preferences.HasProfile();
        preferences.HasScopedMarker();
        preferences.OwnsMany(p => p.Settings, settings =>
        {
            settings.WithOwner().HasForeignKey("OwnerId");
            settings.Property<Guid>("Id").ValueGeneratedOnAdd();
            settings.HasKey("OwnerId", "Id");
            settings.HasIndex("OwnerId", nameof(EstimationSetting.Name)).IsUnique();
        });
        preferences.HasIndex(p => new { p.ProfileId, p.TargetId }).IsUnique().HasFilter("ArchivedAt IS NULL");
        preferences.HasOne<PersonalPkModel>().WithMany().HasForeignKey(p => new { p.PersonalPkModelId, p.ProfileId })
            .HasPrincipalKey(m => new { m.Id, m.ProfileId }).OnDelete(DeleteBehavior.Restrict);

        var adjustments = builder.Entity<PkRouteAdjustment>();
        adjustments.Property<Guid>(ProfileOwnership.ProfileId).ValueGeneratedNever();
        adjustments.Property(a => a.Route).HasConversion<string>();
        adjustments.Property<string>("CanonicalCode").IsRequired();
        models.HasMany(m => m.RouteAdjustments).WithOne()
            .HasForeignKey(nameof(PkRouteAdjustment.ModelId), ProfileOwnership.ProfileId)
            .HasPrincipalKey(m => new { m.Id, m.ProfileId });
        models.Navigation(m => m.RouteAdjustments).AutoInclude();
        adjustments.HasOne<Medication>().WithMany()
            .HasForeignKey(nameof(PkRouteAdjustment.MedicationId), ProfileOwnership.ProfileId)
            .HasPrincipalKey(nameof(Medication.Id), ProfileOwnership.ProfileId).OnDelete(DeleteBehavior.Restrict);
        adjustments.OwnsMany(p => p.Settings, settings =>
        {
            settings.WithOwner().HasForeignKey("OwnerId");
            settings.Property<Guid>("Id").ValueGeneratedOnAdd();
            settings.HasKey("OwnerId", "Id");
            settings.HasIndex("OwnerId", nameof(EstimationSetting.Name)).IsUnique();
        });
        adjustments.HasIndex("ModelId", "CanonicalCode", "Route", "MedicationId")
            .IsUnique().HasFilter("ArchivedAt IS NULL AND MedicationId IS NOT NULL");
        adjustments.HasIndex("ModelId", "CanonicalCode", "Route")
            .IsUnique().HasFilter("ArchivedAt IS NULL AND MedicationId IS NULL");

        models.HasMany(m => m.Parameters).WithOne().HasForeignKey(p => p.ModelId);
        var observations = builder.Entity<PkObservation>();
        observations.Property<Guid>(ProfileOwnership.ProfileId).ValueGeneratedNever();
        models.HasMany(m => m.Observations).WithOne().HasForeignKey(nameof(PkObservation.ModelId), ProfileOwnership.ProfileId)
            .HasPrincipalKey(m => new { m.Id, m.ProfileId });
        models.Navigation(m => m.Parameters).AutoInclude();
        models.Navigation(m => m.Observations).AutoInclude();
        var parameters = builder.Entity<PkParameter>();
        parameters.Property(p => p.Shape).HasConversion<string>();
        parameters.OwnsMany(p => p.Values, cells =>
        {
            cells.ToTable("PkParameterValues");
            cells.WithOwner().HasForeignKey("OwnerId");
            cells.Property<Guid>("Id").ValueGeneratedOnAdd();
            cells.HasKey("OwnerId", "Id");
            cells.HasIndex("OwnerId", "At", "Row", "Column").IsUnique();
            cells.HasIndex("OwnerId", "Row", "Column").IsUnique().HasFilter("At IS NULL");
        });
        parameters.HasIndex(p => new { p.ModelId, p.Name }).IsUnique();
        observations.HasOne<LabItem>().WithMany().HasForeignKey(nameof(PkObservation.LabItemId), ProfileOwnership.ProfileId)
            .HasPrincipalKey(nameof(LabItem.Id), ProfileOwnership.ProfileId).OnDelete(DeleteBehavior.Restrict);
        observations.HasIndex(o => new { o.ModelId, o.LabItemId }).IsUnique();

        var body = builder.Entity<BodyMeasurementRecord>();
        body.HasProfile();
        body.Property(r => r.BustUnit).HasConversion<string>().HasMaxLength(64);
        body.Property(r => r.UnderbustUnit).HasConversion<string>().HasMaxLength(64);
        body.Property(r => r.WaistUnit).HasConversion<string>().HasMaxLength(64);
        body.Property(r => r.HipsUnit).HasConversion<string>().HasMaxLength(64);
        builder.Entity<GeneralMeasurementRecord>().HasProfile();
        var labItems = builder.Entity<LabItem>();
        labItems.HasScopedMarker();
        labItems.Property(i => i.CalibrationReview).HasConversion<string>();
    }
}
