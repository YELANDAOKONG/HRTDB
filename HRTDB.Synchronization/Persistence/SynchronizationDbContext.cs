using Microsoft.EntityFrameworkCore;

namespace HRTDB.Synchronization.Persistence;

internal sealed class SynchronizationDbContext(DbContextOptions<SynchronizationDbContext> options) : DbContext(options)
{
    internal DbSet<DatasetRow> Datasets => Set<DatasetRow>();
    internal DbSet<RevisionRow> Revisions => Set<RevisionRow>();
    internal DbSet<BlockRow> Blocks => Set<BlockRow>();
    internal DbSet<RevisionBlockRow> RevisionBlocks => Set<RevisionBlockRow>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        var datasets = builder.Entity<DatasetRow>();
        datasets.ToTable("SyncDatasets", table => table.HasCheckConstraint("CK_SyncDatasetHead", """
            ("HeadSequence" = 0 AND "HeadCommitId" IS NULL) OR
            ("HeadSequence" > 0 AND "HeadCommitId" IS NOT NULL)
            """));
        datasets.HasKey(dataset => dataset.Id);
        datasets.Property(dataset => dataset.Id).ValueGeneratedNever();

        var revisions = builder.Entity<RevisionRow>();
        revisions.ToTable("SyncRevisions", table =>
        {
            table.HasCheckConstraint("CK_SyncRevisionSequence", """
                ("Sequence" = 1 AND "ParentCommitId" IS NULL) OR
                ("Sequence" > 1 AND "ParentCommitId" IS NOT NULL)
                """);
            table.HasCheckConstraint("CK_SyncRevisionKeyEpoch", "\"KeyEpoch\" > 0");
        });
        revisions.HasKey(revision => new { revision.DatasetId, revision.Sequence });
        revisions.HasAlternateKey(revision => new { revision.DatasetId, revision.CommitId });
        revisions.HasOne<DatasetRow>().WithMany().HasForeignKey(revision => revision.DatasetId)
            .OnDelete(DeleteBehavior.Restrict);

        var blocks = builder.Entity<BlockRow>();
        blocks.ToTable("SyncBlocks", table => table.HasCheckConstraint("CK_SyncBlockKeyEpoch", "\"KeyEpoch\" > 0"));
        blocks.HasKey(block => new { block.DatasetId, block.BlockId });
        blocks.HasOne<DatasetRow>().WithMany().HasForeignKey(block => block.DatasetId)
            .OnDelete(DeleteBehavior.Restrict);

        var links = builder.Entity<RevisionBlockRow>();
        links.ToTable("SyncRevisionBlocks");
        links.HasKey(link => new { link.DatasetId, link.Sequence, link.BlockId });
        links.HasOne<RevisionRow>().WithMany().HasForeignKey(link => new { link.DatasetId, link.Sequence })
            .OnDelete(DeleteBehavior.Restrict);
        links.HasOne<BlockRow>().WithMany().HasForeignKey(link => new { link.DatasetId, link.BlockId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
