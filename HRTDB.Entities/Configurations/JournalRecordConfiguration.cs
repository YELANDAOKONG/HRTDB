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

        // Optional: Ensure MoodScore stays within [0, 1] at the database level if supported,
        // but typically handled in application logic.
        // builder.ToTable(t => t.HasCheckConstraint("CK_Journal_MoodScore", "\"MoodScore\" >= 0 AND \"MoodScore\" <= 1"));

        builder.Property(j => j.Content)
               .HasMaxLength(32768); // 4000 is a safe length for long-form journal entries
    }
}
