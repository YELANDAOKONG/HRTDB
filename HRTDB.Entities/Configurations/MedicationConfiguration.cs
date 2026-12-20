using HRTDB.Domain;
using HRTDB.Domain.Models;
using Newtonsoft.Json;
using MedicationEntity = HRTDB.Entities.Entities.Medication;
using MedicationLogEntity = HRTDB.Entities.Entities.MedicationLog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HRTDB.Entities.Configurations;

internal sealed class MedicationConfiguration : IEntityTypeConfiguration<MedicationEntity>
{
    public void Configure(EntityTypeBuilder<MedicationEntity> builder)
    {
        builder.ToTable("Medications", table => table.HasCheckConstraint("CK_PatchRate",
            "PatchReleaseMcgPerDay IS NULL OR CAST(PatchReleaseMcgPerDay AS REAL) > 0"));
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

        builder.Property(m => m.CompoundInfo).HasConversion(
            value => JsonConvert.SerializeObject(value, HrtDbJsonSettings.Default),
            json => JsonConvert.DeserializeObject<CompoundInfo>(json, HrtDbJsonSettings.Default));

        builder.HasMany<MedicationLogEntity>(m => m.MedicationLogs)
               .WithOne(l => l.Medication)
               .HasForeignKey(l => l.MedicationId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
