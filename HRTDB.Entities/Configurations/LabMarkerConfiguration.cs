using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using HRTDB.Domain.Models;

namespace HRTDB.Entities.Configurations;

internal sealed class LabMarkerConfiguration : IEntityTypeConfiguration<LabMarker>
{
    public void Configure(EntityTypeBuilder<LabMarker> builder)
    {
        builder.ToTable("LabMarkers", table => table.HasCheckConstraint("CK_LabMarkerOwner", $"""
            (IsBuiltIn = 1 AND ProfileId IS NULL AND MarkerScopeId = '{ProfileOwnership.SharedScope}') OR
            (IsBuiltIn = 0 AND ProfileId IS NOT NULL AND MarkerScopeId = ProfileId)
            """));
        builder.HasKey(m => m.Id);
        builder.HasProfile();
        builder.Property<Guid>(ProfileOwnership.MarkerScopeId).ValueGeneratedNever();
        builder.HasData(BuiltInLabMarkers.Create().Select(m => new
        {
            m.Id, m.Code, m.DisplayName, m.DefaultUnit, m.Category, m.IsBuiltIn, m.CreatedAt, m.UpdatedAt,
            MarkerScopeId = Guid.Empty,
        }));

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

        // Custom codes are local to a profile; shared codes have a separate scope.
        builder.HasIndex(m => new { m.ProfileId, m.Code }).IsUnique();
        builder.HasIndex(m => m.Code).HasFilter("ProfileId IS NULL").IsUnique();
    }
}
