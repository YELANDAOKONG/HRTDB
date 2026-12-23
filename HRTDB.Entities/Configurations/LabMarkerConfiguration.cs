using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using HRTDB.Domain.Models;

namespace HRTDB.Entities.Configurations;

internal sealed class LabMarkerConfiguration : IEntityTypeConfiguration<LabMarker>
{
    public void Configure(EntityTypeBuilder<LabMarker> builder)
    {
        builder.ToTable("LabMarkers");
        builder.HasKey(m => m.Id);
        builder.HasData(BuiltInLabMarkers.Create());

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

        builder.HasMany<LabItem>()
               .WithOne()
               .HasForeignKey(i => i.MarkerId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
