using HRTDB.Entities.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HRTDB.Entities.Configurations;

internal sealed class LabReportConfiguration : IEntityTypeConfiguration<LabReport>
{
    public void Configure(EntityTypeBuilder<LabReport> builder)
    {
        builder.ToTable("LabReports");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Laboratory)
               .HasMaxLength(512);

        builder.Property(r => r.Notes)
               .HasMaxLength(4096);

        builder.HasIndex(r => new { r.CollectionDate, r.CollectionTime });
        builder.HasIndex(r => new { r.SourceApp, r.ExternalId }).IsUnique();

        builder.HasMany(r => r.Items)
               .WithOne(i => i.Report)
               .HasForeignKey(i => i.ReportId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
