using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using HRTDB.Domain.Models;
using MedicationLogEntity = HRTDB.Entities.Encryption.Entities.MedicationLog;

namespace HRTDB.Entities.Encryption.Configurations;

internal sealed class MedicationConfiguration : IEntityTypeConfiguration<Medication>
{
    public void Configure(EntityTypeBuilder<Medication> builder)
    {
        builder.ToTable("Medications");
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

        builder.Property(m => m.CommonRoutes).HasConversion(EnumList<Domain.Enums.RouteOfAdministration>.Converter, EnumList<Domain.Enums.RouteOfAdministration>.Comparer);

        builder.Property(m => m.Notes)
               .HasMaxLength(4096);

        builder.OwnsOne(m => m.CompoundInfo).ConfigureFormulation("Medication");

        builder.HasMany<MedicationLogEntity>()
               .WithOne(l => l.Medication)
               .HasForeignKey(l => new { l.MedicationId, l.ProfileId })
               .HasPrincipalKey(m => new { m.Id, m.ProfileId })
               .OnDelete(DeleteBehavior.Restrict);
    }
}
