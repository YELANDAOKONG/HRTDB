using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;   // CompoundInfo, ActiveIngredient (owned entity value types)
using MedicationEntity = HRTDB.Entities.Entities.Medication;
using MedicationLogEntity = HRTDB.Entities.Entities.MedicationLog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HRTDB.Entities.Configurations;

internal sealed class MedicationConfiguration : IEntityTypeConfiguration<MedicationEntity>
{
    public void Configure(EntityTypeBuilder<MedicationEntity> builder)
    {
        builder.ToTable("Medications", table => table.HasCheckConstraint("CK_MedicationStrength",
            "(StrengthMg IS NULL AND StrengthPerUnit IS NULL OR " +
            "StrengthMg IS NOT NULL AND CAST(StrengthMg AS REAL) > 0 AND StrengthPerUnit IS NOT NULL) " +
            "AND (PatchReleaseMcgPerDay IS NULL OR CAST(PatchReleaseMcgPerDay AS REAL) > 0)"));
        builder.Property(m => m.StrengthPerUnit).HasConversion<string>();
        builder.HasIndex(m => m.SubstanceCode);
        builder.HasKey(m => m.Id);

        builder.Property(m => m.GenericName)
               .IsRequired()
               .HasMaxLength(512);

        builder.Property(m => m.BrandName)
               .HasMaxLength(512);

        builder.Property(m => m.Category)
               .HasConversion<string>()
               .HasMaxLength(64);

        // List<RouteOfAdministration> stored as a JSON primitive collection.
        // Each element is serialised as its string representation.
        builder.PrimitiveCollection(m => m.CommonRoutes)
               .ElementType(e => e.HasConversion<string>());

        builder.Property(m => m.Notes)
               .HasMaxLength(4096);

        // CompoundInfo + its Ingredients list → single JSON column "CompoundInfo".
        builder.OwnsOne(m => m.CompoundInfo, ci =>
        {
            ci.ToJson();

            ci.Property(c => c.VehicleOrBase).HasMaxLength(1024);
            ci.Property(c => c.BatchInfo).HasMaxLength(1024);
            ci.Property(c => c.Notes).HasMaxLength(4096);

            ci.OwnsMany(c => c.Ingredients, ai =>
            {
                ai.Property(a => a.SubstanceName).HasMaxLength(512);
                ai.Property(a => a.ConcentrationUnit).HasMaxLength(64);
            });
        });

        builder.HasMany<MedicationLogEntity>(m => m.MedicationLogs)
               .WithOne(l => l.Medication)
               .HasForeignKey(l => l.MedicationId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
