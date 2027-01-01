using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using HRTDB.Domain.Models;

namespace HRTDB.Entities.Encryption.Configurations;

internal sealed class LabReportConfiguration : IEntityTypeConfiguration<LabReport>
{
    public void Configure(EntityTypeBuilder<LabReport> builder)
    {
        builder.ToTable("LabReports", table => table.HasCheckConstraint("CK_ReportTime",
            "ReportTime IS NULL OR ReportDate IS NOT NULL"));
        builder.HasKey(r => r.Id);
        builder.HasProfile();
        builder.Property(r => r.SourceKind).HasConversion<string>();

        builder.Property(r => r.Laboratory)
               .HasMaxLength(512);

        builder.Property(r => r.Notes)
               .HasMaxLength(4096);

        builder.HasIndex(r => new { r.ProfileId, r.CollectionDate, r.CollectionTime });
        builder.HasIndex(r => new { r.ProfileId, r.SourceApp, r.ExternalId }).IsUnique();

        builder.HasMany(r => r.Items)
               .WithOne()
               .HasForeignKey(nameof(LabItem.ReportId), ProfileOwnership.ProfileId)
               .HasPrincipalKey(r => new { r.Id, r.ProfileId })
               .OnDelete(DeleteBehavior.Cascade);
    }
}
