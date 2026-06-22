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
        builder.ToTable("Medications");
        builder.HasKey(m => m.Id);

        builder.Property(m => m.GenericName)
               .IsRequired()
               .HasMaxLength(300);

        builder.Property(m => m.BrandName)
               .HasMaxLength(300);

        builder.Property(m => m.Category)
               .HasConversion<string>()
               .HasMaxLength(50);

        // List<RouteOfAdministration> stored as a JSON primitive collection.
        // Each element is serialised as its string representation.
        builder.PrimitiveCollection(m => m.CommonRoutes)
               .ElementType(e => e.HasConversion<string>());

        builder.Property(m => m.Notes)
               .HasMaxLength(2000);

        // CompoundInfo + its Ingredients list → single JSON column "CompoundInfo".
        builder.OwnsOne(m => m.CompoundInfo, ci =>
        {
            ci.ToJson();

            ci.Property(c => c.VehicleOrBase).HasMaxLength(500);
            ci.Property(c => c.BatchInfo).HasMaxLength(500);
            ci.Property(c => c.Notes).HasMaxLength(2000);

            ci.OwnsMany(c => c.Ingredients, ai =>
            {
                ai.Property(a => a.SubstanceName).HasMaxLength(300);
                ai.Property(a => a.ConcentrationUnit).HasMaxLength(50);
            });
        });

        builder.HasMany<MedicationLogEntity>(m => m.MedicationLogs)
               .WithOne(l => l.Medication)
               .HasForeignKey(l => l.MedicationId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
