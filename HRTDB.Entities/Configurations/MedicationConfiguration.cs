using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Newtonsoft.Json;

using HRTDB.Domain;
using HRTDB.Domain.Models;
using MedicationLogEntity = HRTDB.Entities.Entities.MedicationLog;

namespace HRTDB.Entities.Configurations;

internal sealed class MedicationConfiguration : IEntityTypeConfiguration<Medication>
{
    public void Configure(EntityTypeBuilder<Medication> builder)
    {
        builder.ToTable("Medications", table => table.HasCheckConstraint("CK_PatchRate",
            "PatchReleaseMcgPerDay IS NULL OR CAST(PatchReleaseMcgPerDay AS REAL) > 0"));
        builder.HasIndex(m => m.SubstanceCode);
        builder.HasKey(m => m.Id);
        builder.HasProfile();

        builder.Property(m => m.GenericName)
               .IsRequired()
               .HasMaxLength(512);

        builder.Property(m => m.BrandName)
               .HasMaxLength(512);

        builder.Property(m => m.ProductCode)
               .HasMaxLength(256);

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
            value => JsonConvert.SerializeObject(value, HrtDbSerializationSettings.Default),
            json => JsonConvert.DeserializeObject<CompoundInfo>(json, HrtDbSerializationSettings.Default));

        builder.HasMany<MedicationLogEntity>()
               .WithOne(l => l.Medication)
               .HasForeignKey(l => new { l.MedicationId, l.ProfileId })
               .HasPrincipalKey(m => new { m.Id, m.ProfileId })
               .OnDelete(DeleteBehavior.Restrict);
    }
}
