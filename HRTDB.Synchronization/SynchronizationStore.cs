using System.Collections.Immutable;
using System.Linq.Expressions;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

using HRTDB.Synchronization.Models;
using HRTDB.Synchronization.Persistence;

namespace HRTDB.Synchronization;

/// <summary>Stores opaque synchronization payloads in a dedicated SQLite database.</summary>
/// <remarks>The caller supplies an authorized owner and authenticates ciphertext on the client.</remarks>
public sealed class SynchronizationStore
{
    public const int MaxCiphertextBytes = 4 * 1024 * 1024;
    public const int MaxBlocksPerRevision = 4096;
    public const int MaxPageSize = 100;

    private static readonly Expression<Func<RevisionRow, RevisionHeader>> Header = revision =>
        new RevisionHeader(revision.Sequence, revision.CommitId, revision.ParentCommitId, revision.KeyEpoch);

    private readonly string _databasePath;
    private readonly DbContextOptions<SynchronizationDbContext> _options;

    public SynchronizationStore(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        _databasePath = Path.GetFullPath(databasePath);
        _options = CreateOptions(SqliteOpenMode.ReadWrite);
    }

    /// <summary>Creates a standalone draft database; does not upgrade an existing schema.</summary>
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var db = new SynchronizationDbContext(CreateOptions(SqliteOpenMode.ReadWriteCreate));
        if (!await db.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false))
        {
            // EnsureCreated also returns false for unrelated databases that already contain tables.
            await db.Datasets.AsNoTracking().Take(1).ToArrayAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<Guid> CreateDatasetAsync(Guid ownerId, CancellationToken cancellationToken = default)
    {
        ValidateId(ownerId, nameof(ownerId));
        await using var db = new SynchronizationDbContext(_options);
        var id = Guid.NewGuid();
        db.Datasets.Add(new DatasetRow { Id = id, OwnerId = ownerId });
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return id;
    }

    public async Task<RevisionHeader?> GetHeadAsync(Guid ownerId, Guid datasetId,
        CancellationToken cancellationToken = default)
    {
        ValidateScope(ownerId, datasetId);
        await using var db = new SynchronizationDbContext(_options);
        return await OwnedRevisions(db, ownerId, datasetId).OrderByDescending(revision => revision.Sequence)
            .Select(Header).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<ImmutableArray<RevisionHeader>> ListRevisionsAsync(Guid ownerId, Guid datasetId,
        long afterSequence, int limit, CancellationToken cancellationToken = default)
    {
        ValidateScope(ownerId, datasetId);
        ArgumentOutOfRangeException.ThrowIfNegative(afterSequence);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, MaxPageSize);
        await using var db = new SynchronizationDbContext(_options);
        var headers = await OwnedRevisions(db, ownerId, datasetId).Where(revision => revision.Sequence > afterSequence)
            .OrderBy(revision => revision.Sequence).Take(limit).Select(Header)
            .ToArrayAsync(cancellationToken).ConfigureAwait(false);
        return ImmutableArray.CreateRange(headers);
    }

    public async Task<StoredRevision?> ReadRevisionAsync(Guid ownerId, Guid datasetId, long sequence,
        CancellationToken cancellationToken = default)
    {
        ValidateScope(ownerId, datasetId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sequence);
        await using var db = new SynchronizationDbContext(_options);
        var revision = await OwnedRevisions(db, ownerId, datasetId).SingleOrDefaultAsync(
            row => row.Sequence == sequence, cancellationToken).ConfigureAwait(false);
        if (revision is null)
        {
            return null;
        }

        var blocks = await RevisionBlockIds(db, datasetId, sequence).OrderBy(id => id)
            .ToArrayAsync(cancellationToken).ConfigureAwait(false);
        return new StoredRevision(ToHeader(revision), ImmutableArray.CreateRange(revision.Manifest),
            ImmutableArray.CreateRange(blocks));
    }

    public async Task<EncryptedBlock?> ReadBlockAsync(Guid ownerId, Guid datasetId, Guid blockId,
        CancellationToken cancellationToken = default)
    {
        ValidateScope(ownerId, datasetId);
        ValidateId(blockId, nameof(blockId));
        await using var db = new SynchronizationDbContext(_options);
        // Staged uploads must not be visible before a revision has been published.
        var block = await db.Blocks.AsNoTracking().SingleOrDefaultAsync(row => row.DatasetId == datasetId
            && row.BlockId == blockId && OwnedDataset(db, ownerId, datasetId).Any()
            && db.RevisionBlocks.Any(link => link.DatasetId == datasetId && link.BlockId == blockId),
            cancellationToken).ConfigureAwait(false);
        return block is null ? null : new EncryptedBlock(block.BlockId, block.KeyEpoch,
            ImmutableArray.CreateRange(block.Ciphertext));
    }

    public async Task<BlockWriteStatus> StageBlockAsync(Guid ownerId, Guid datasetId, EncryptedBlock block,
        CancellationToken cancellationToken = default)
    {
        ValidateScope(ownerId, datasetId);
        ArgumentNullException.ThrowIfNull(block);
        ValidateId(block.BlockId, nameof(block.BlockId));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(block.KeyEpoch);
        ValidateCiphertext(block.Ciphertext, nameof(block.Ciphertext));

        await using var db = new SynchronizationDbContext(_options);
        // SQLite's non-deferred write transaction serializes the lookup and insert across connections.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        if (!await OwnedDataset(db, ownerId, datasetId).AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            return BlockWriteStatus.DatasetNotFound;
        }

        var existing = await db.Blocks.AsNoTracking().SingleOrDefaultAsync(
            row => row.DatasetId == datasetId && row.BlockId == block.BlockId, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            return existing.KeyEpoch == block.KeyEpoch && block.Ciphertext.AsSpan().SequenceEqual(existing.Ciphertext)
                ? BlockWriteStatus.Staged : BlockWriteStatus.BlockMismatch;
        }

        db.Blocks.Add(new BlockRow
        {
            DatasetId = datasetId, BlockId = block.BlockId, KeyEpoch = block.KeyEpoch,
            Ciphertext = block.Ciphertext.ToArray(),
        });
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return BlockWriteStatus.Staged;
    }

    public async Task<PublishResult> PublishAsync(Guid ownerId, Guid datasetId, RevisionSubmission submission,
        CancellationToken cancellationToken = default)
    {
        ValidateScope(ownerId, datasetId);
        ValidateSubmission(submission);
        await using var db = new SynchronizationDbContext(_options);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var dataset = OwnedDataset(db, ownerId, datasetId);
        // Both the head change and the revision become visible at commit, or neither does.
        var changed = await dataset.Where(row => row.HeadCommitId == submission.ParentCommitId)
            .ExecuteUpdateAsync(update => update
                .SetProperty(row => row.HeadCommitId, (Guid?)submission.CommitId)
                .SetProperty(row => row.HeadSequence, row => row.HeadSequence + 1), cancellationToken)
            .ConfigureAwait(false);
        if (changed == 0 && !await dataset.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            return new PublishResult(PublishStatus.DatasetNotFound);
        }

        // Check retries even when a later revision has already moved the head.
        var existing = await db.Revisions.AsNoTracking().SingleOrDefaultAsync(
            revision => revision.DatasetId == datasetId && revision.CommitId == submission.CommitId,
            cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            return await MatchSubmissionAsync(db, existing, submission, cancellationToken).ConfigureAwait(false);
        }

        if (changed == 0)
        {
            return new PublishResult(PublishStatus.Conflict);
        }

        var blockIds = submission.BlockIds.ToArray();
        var present = await db.Blocks.CountAsync(block => block.DatasetId == datasetId && blockIds.Contains(block.BlockId),
            cancellationToken).ConfigureAwait(false);
        if (present != blockIds.Length)
        {
            return new PublishResult(PublishStatus.MissingBlocks);
        }

        var sequence = await dataset.Select(row => row.HeadSequence).SingleAsync(cancellationToken).ConfigureAwait(false);
        var revision = new RevisionRow
        {
            DatasetId = datasetId, Sequence = sequence, CommitId = submission.CommitId,
            ParentCommitId = submission.ParentCommitId, KeyEpoch = submission.KeyEpoch,
            Manifest = submission.Manifest.ToArray(),
        };
        db.Revisions.Add(revision);
        db.RevisionBlocks.AddRange(blockIds.Select(id => new RevisionBlockRow
        {
            DatasetId = datasetId, Sequence = sequence, BlockId = id,
        }));
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return new PublishResult(PublishStatus.Published, ToHeader(revision));
    }

    private DbContextOptions<SynchronizationDbContext> CreateOptions(SqliteOpenMode mode)
    {
        var connection = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath, Mode = mode, ForeignKeys = true,
        };
        return new DbContextOptionsBuilder<SynchronizationDbContext>().UseSqlite(connection.ToString()).Options;
    }

    private static IQueryable<DatasetRow> OwnedDataset(SynchronizationDbContext db, Guid ownerId, Guid datasetId) =>
        db.Datasets.Where(dataset => dataset.Id == datasetId && dataset.OwnerId == ownerId);

    private static IQueryable<RevisionRow> OwnedRevisions(SynchronizationDbContext db, Guid ownerId, Guid datasetId) =>
        db.Revisions.AsNoTracking().Where(revision => revision.DatasetId == datasetId
            && OwnedDataset(db, ownerId, datasetId).Any());

    private static IQueryable<Guid> RevisionBlockIds(SynchronizationDbContext db, Guid datasetId, long sequence) =>
        db.RevisionBlocks.Where(link => link.DatasetId == datasetId && link.Sequence == sequence).Select(link => link.BlockId);

    private static RevisionHeader ToHeader(RevisionRow revision) =>
        new(revision.Sequence, revision.CommitId, revision.ParentCommitId, revision.KeyEpoch);

    private static async Task<PublishResult> MatchSubmissionAsync(SynchronizationDbContext db, RevisionRow existing,
        RevisionSubmission submission, CancellationToken cancellationToken)
    {
        if (existing.ParentCommitId != submission.ParentCommitId || existing.KeyEpoch != submission.KeyEpoch
            || !submission.Manifest.AsSpan().SequenceEqual(existing.Manifest))
        {
            return new PublishResult(PublishStatus.CommitMismatch);
        }

        var blocks = await RevisionBlockIds(db, existing.DatasetId, existing.Sequence)
            .ToArrayAsync(cancellationToken).ConfigureAwait(false);
        return submission.BlockIds.Length == blocks.Length && submission.BlockIds.ToHashSet().SetEquals(blocks)
            ? new PublishResult(PublishStatus.Published, ToHeader(existing))
            : new PublishResult(PublishStatus.CommitMismatch);
    }

    private static void ValidateScope(Guid ownerId, Guid datasetId)
    {
        ValidateId(ownerId, nameof(ownerId));
        ValidateId(datasetId, nameof(datasetId));
    }

    private static void ValidateSubmission(RevisionSubmission submission)
    {
        ArgumentNullException.ThrowIfNull(submission);
        ValidateId(submission.CommitId, nameof(submission.CommitId));
        if (submission.ParentCommitId == Guid.Empty || submission.ParentCommitId == submission.CommitId)
        {
            throw new ArgumentException("Invalid parent commit identifier.", nameof(submission));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(submission.KeyEpoch);
        ValidateCiphertext(submission.Manifest, nameof(submission.Manifest));
        if (submission.BlockIds.IsDefaultOrEmpty || submission.BlockIds.Length > MaxBlocksPerRevision
            || submission.BlockIds.Contains(Guid.Empty) || submission.BlockIds.ToHashSet().Count != submission.BlockIds.Length)
        {
            throw new ArgumentException("Expected a nonempty, bounded set of distinct block identifiers.", nameof(submission));
        }
    }

    private static void ValidateId(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("The identifier cannot be empty.", parameterName);
        }
    }

    private static void ValidateCiphertext(ImmutableArray<byte> bytes, string parameterName)
    {
        if (bytes.IsDefaultOrEmpty || bytes.Length > MaxCiphertextBytes)
        {
            throw new ArgumentException("Expected a nonempty, bounded ciphertext payload.", parameterName);
        }
    }
}
