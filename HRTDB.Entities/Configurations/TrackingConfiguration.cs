using System.Collections.Immutable;
using HRTDB.Domain;
using HRTDB.Entities.Entities;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using Models = HRTDB.Domain.Models;

namespace HRTDB.Entities.Configurations;

internal static class TrackingConfiguration
{
    public static void ConfigureTracking(this ModelBuilder builder)
    {
        var plans = builder.Entity<Models.MedicationPlan>();
        plans.HasMany(p => p.Doses).WithOne().HasForeignKey(d => d.PlanId);
        plans.Navigation(p => p.Doses).AutoInclude();

        var doses = builder.Entity<Models.PlanDose>();
        doses.HasOne<Medication>().WithMany().HasForeignKey(d => d.MedicationId).OnDelete(DeleteBehavior.Restrict);
        doses.Property(d => d.Route).HasConversion<string>();
        doses.Property(d => d.Unit).HasConversion<string>();
        doses.PrimitiveCollection(d => d.Weekdays).ElementType(e => e.HasConversion<string>());

        var logs = builder.Entity<MedicationLog>();
        logs.HasOne<Models.PlanDose>().WithMany()
            .HasForeignKey(l => new { l.PlanDoseId, l.MedicationId })
            .HasPrincipalKey(d => new { d.Id, d.MedicationId }).OnDelete(DeleteBehavior.Restrict);
        logs.HasIndex(l => new { l.PlanDoseId, l.ScheduledAt }).IsUnique();

        var lots = builder.Entity<Models.InventoryLot>();
        lots.HasOne<Medication>().WithMany().HasForeignKey(l => l.MedicationId).OnDelete(DeleteBehavior.Restrict);
        lots.Property(l => l.Unit).HasConversion<string>();
        lots.Property(l => l.Entries).HasConversion(
            entries => JsonConvert.SerializeObject(entries, HrtDbJsonSettings.Default),
            json => JsonConvert.DeserializeObject<ImmutableList<Models.StockEntry>>(json, HrtDbJsonSettings.Default)!);
        lots.HasIndex(l => new { l.MedicationId, l.ExpiresOn });

        builder.Entity<Models.MedicalEvent>().Property(e => e.Type).HasConversion<string>();
        builder.Entity<Models.SymptomDefinition>().HasIndex(d => d.Name).IsUnique();
        var symptoms = builder.Entity<Models.SymptomRecord>();
        symptoms.HasOne<Models.SymptomDefinition>().WithMany().HasForeignKey(s => s.SymptomDefinitionId)
            .OnDelete(DeleteBehavior.Restrict);
        symptoms.HasOne<JournalRecord>().WithMany().HasForeignKey(s => s.JournalRecordId)
            .OnDelete(DeleteBehavior.SetNull);

        var files = builder.Entity<Models.Attachment>();
        files.ToTable("Attachments", t => t.HasCheckConstraint("CK_Attachment", """
            (LabReportId IS NOT NULL) + (MedicationId IS NOT NULL) +
            (MedicalEventId IS NOT NULL) + (JournalRecordId IS NOT NULL) = 1 AND length(Content) > 0
            """));
        files.HasOne<LabReport>().WithMany().HasForeignKey(f => f.LabReportId).OnDelete(DeleteBehavior.Restrict);
        files.HasOne<Medication>().WithMany().HasForeignKey(f => f.MedicationId).OnDelete(DeleteBehavior.Restrict);
        files.HasOne<Models.MedicalEvent>().WithMany().HasForeignKey(f => f.MedicalEventId).OnDelete(DeleteBehavior.Restrict);
        files.HasOne<JournalRecord>().WithMany().HasForeignKey(f => f.JournalRecordId).OnDelete(DeleteBehavior.Restrict);

        var models = builder.Entity<Models.PersonalPkModel>();
        models.HasOne<Medication>().WithMany().HasForeignKey(m => m.MedicationId).OnDelete(DeleteBehavior.Restrict);
        models.HasOne<LabMarker>().WithMany().HasForeignKey(m => m.MarkerId).OnDelete(DeleteBehavior.Restrict);
        models.Property(m => m.Route).HasConversion<string>();
        models.HasIndex(m => new { m.MedicationId, m.Route, m.MarkerId, m.ModelName, m.ModelVersion, m.Revision })
            .IsUnique();
        models.HasMany(m => m.Parameters).WithOne().HasForeignKey(p => p.ModelId);
        models.HasMany(m => m.Observations).WithOne().HasForeignKey(o => o.ModelId);
        models.Navigation(m => m.Parameters).AutoInclude();
        models.Navigation(m => m.Observations).AutoInclude();
        builder.Entity<Models.PkParameter>().HasIndex(p => new { p.ModelId, p.Name }).IsUnique();
        var observations = builder.Entity<Models.PkObservation>();
        observations.HasOne<LabItem>().WithMany().HasForeignKey(o => o.LabItemId).OnDelete(DeleteBehavior.Restrict);
        observations.HasIndex(o => new { o.ModelId, o.LabItemId }).IsUnique();

        builder.Entity<BodyMeasurementRecord>().Property(r => r.CircumferenceUnit).HasConversion<string>();
        builder.Entity<LabItem>().Property(i => i.CalibrationReview).HasConversion<string>();
    }
}
