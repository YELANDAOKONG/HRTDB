using HRTDB.Domain.Enums;
using HRTDB.Entities.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HRTDB.Entities.Configurations;

internal sealed class LabMarkerConfiguration : IEntityTypeConfiguration<LabMarker>
{
    public void Configure(EntityTypeBuilder<LabMarker> builder)
    {
        builder.ToTable("LabMarkers");
        builder.HasKey(m => m.Id);

        builder.Property(m => m.Code)
               .IsRequired()
               .HasMaxLength(64);

        builder.Property(m => m.DisplayName)
               .IsRequired()
               .HasMaxLength(256);

        builder.Property(m => m.DefaultUnit)
               .HasConversion<string>()
               .HasMaxLength(64);

        builder.Property(m => m.Category)
               .HasConversion<string>()
               .HasMaxLength(64);

        // Code should be unique across all markers.
        builder.HasIndex(m => m.Code).IsUnique();

        builder.HasMany(m => m.LabItems)
               .WithOne(i => i.Marker)
               .HasForeignKey(i => i.MarkerId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
