using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using JournalRecordEntity = HRTDB.Entities.Entities.JournalRecord;

namespace HRTDB.Entities.Configurations;

internal sealed class JournalRecordConfiguration : IEntityTypeConfiguration<JournalRecordEntity>
{
    public void Configure(EntityTypeBuilder<JournalRecordEntity> builder)
    {
        builder.ToTable("JournalRecords");
        builder.HasKey(j => j.Id);

        // MoodScore range [0, 1] is enforced at the application layer.

        builder.Property(j => j.Title)
               .HasMaxLength(256);

        builder.Property(j => j.Content)
               .HasMaxLength(32768);

        builder.HasIndex(j => j.Date);
    }
}
