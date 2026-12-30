using System.Collections.Immutable;
using System.Security.Cryptography;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

using HRTDB.Cryptography.Algorithms;
using HRTDB.Synchronization.Models;

namespace HRTDB.Synchronization.Tests;

public sealed class SynchronizationStoreTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("hrtdb-sync-").FullName;
    private readonly Guid _ownerId = Guid.NewGuid();

    private string DatabasePath => Path.Combine(_directory, "Synchronization.db");

    [Fact]
    public async Task InitializeAsync_ExistingUnrelatedSchema_DoesNotCreateSyncTables()
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE Profiles (Id TEXT PRIMARY KEY); INSERT INTO Profiles VALUES ('example');";
        await command.ExecuteNonQueryAsync();

        var store = new SynchronizationStore(DatabasePath);
        await Assert.ThrowsAsync<SqliteException>(() => store.InitializeAsync());

        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name LIKE 'Sync%';";
        Assert.Equal(0L, await command.ExecuteScalarAsync());
        command.CommandText = "SELECT Id FROM Profiles;";
        Assert.Equal("example", await command.ExecuteScalarAsync());
    }

    [Fact]
    public async Task PublishAsync_MissingBlock_RollsBackHeadAndHidesStagedBlocks()
    {
        var store = await OpenStoreAsync();
        var dataset = await store.CreateDatasetAsync(_ownerId);
        var present = Block();
        var missing = Block();
        await StageAsync(store, dataset, present);

        var submission = Submission(parentCommitId: null, present.BlockId, missing.BlockId);
        var incomplete = await store.PublishAsync(_ownerId, dataset, submission);

        Assert.Equal(PublishStatus.MissingBlocks, incomplete.Status);
        Assert.Null(await store.GetHeadAsync(_ownerId, dataset));
        Assert.Null(await store.ReadRevisionAsync(_ownerId, dataset, sequence: 1));
        Assert.Null(await store.ReadBlockAsync(_ownerId, dataset, present.BlockId));

        await StageAsync(store, dataset, missing);
        var complete = await store.PublishAsync(_ownerId, dataset, submission);

        Assert.Equal(PublishStatus.Published, complete.Status);
        Assert.Equal(1, Assert.IsType<RevisionHeader>(complete.Revision).Sequence);
        Assert.NotNull(await store.ReadBlockAsync(_ownerId, dataset, present.BlockId));
    }

    [Fact]
    public async Task PublishAsync_BlockReferenceInsertFails_DoesNotLeaveAPartialRevision()
    {
        var store = await OpenStoreAsync();
        var dataset = await store.CreateDatasetAsync(_ownerId);
        var block = Block();
        await StageAsync(store, dataset, block);
        var submission = Submission(parentCommitId: null, block.BlockId);

        await using var connection = CreateConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TRIGGER RejectRevisionBlock BEFORE INSERT ON SyncRevisionBlocks
            BEGIN SELECT RAISE(ABORT, 'Test write failure'); END;
            """;
        await command.ExecuteNonQueryAsync();

        await Assert.ThrowsAsync<DbUpdateException>(() => store.PublishAsync(_ownerId, dataset, submission));
        Assert.Null(await store.GetHeadAsync(_ownerId, dataset));
        Assert.Null(await store.ReadBlockAsync(_ownerId, dataset, block.BlockId));

        command.CommandText = "DROP TRIGGER RejectRevisionBlock;";
        await command.ExecuteNonQueryAsync();
        var retry = await store.PublishAsync(_ownerId, dataset, submission);
        Assert.Equal(PublishStatus.Published, retry.Status);
        Assert.Equal(1, Assert.IsType<RevisionHeader>(retry.Revision).Sequence);
    }

    [Fact]
    public async Task PublishAsync_TwoWritersWithSameParent_OnlyOneCreatesARevision()
    {
        var store = await OpenStoreAsync();
        var otherConnection = new SynchronizationStore(DatabasePath);
        var dataset = await store.CreateDatasetAsync(_ownerId);
        var block = Block();
        await StageAsync(store, dataset, block);
        var first = Submission(parentCommitId: null, block.BlockId);
        await store.PublishAsync(_ownerId, dataset, first);

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var writers = new[] { store, otherConnection }.Select(writer => Task.Run(async () =>
        {
            await start.Task;
            return await writer.PublishAsync(_ownerId, dataset, Submission(first.CommitId, block.BlockId));
        })).ToArray();
        start.SetResult();
        var results = await Task.WhenAll(writers);

        var accepted = Assert.Single(results, result => result.Status == PublishStatus.Published);
        Assert.Single(results, result => result.Status == PublishStatus.Conflict);
        Assert.Equal(2, Assert.IsType<RevisionHeader>(accepted.Revision).Sequence);
        Assert.Equal(accepted.Revision, await store.GetHeadAsync(_ownerId, dataset));
        Assert.Null(await store.ReadRevisionAsync(_ownerId, dataset, sequence: 3));
    }

    [Fact]
    public async Task PublishAsync_ReplayedCommit_ReturnsOriginalRevisionUnlessPayloadChanged()
    {
        var store = await OpenStoreAsync();
        var dataset = await store.CreateDatasetAsync(_ownerId);
        var firstBlock = Block();
        var secondBlock = Block();
        await StageAsync(store, dataset, firstBlock);
        await StageAsync(store, dataset, secondBlock);
        var first = Submission(parentCommitId: null, firstBlock.BlockId, secondBlock.BlockId);
        var original = await store.PublishAsync(_ownerId, dataset, first);
        var next = await store.PublishAsync(_ownerId, dataset, Submission(first.CommitId, firstBlock.BlockId));

        var anotherConnection = new SynchronizationStore(DatabasePath);
        var replay = await anotherConnection.PublishAsync(_ownerId, dataset,
            first with { BlockIds = [secondBlock.BlockId, firstBlock.BlockId] });
        var changedManifest = await anotherConnection.PublishAsync(_ownerId, dataset,
            first with { Manifest = [0xEE] });
        var changedBase = await anotherConnection.PublishAsync(_ownerId, dataset,
            first with { ParentCommitId = next.Revision!.CommitId });
        var changedBlocks = await anotherConnection.PublishAsync(_ownerId, dataset,
            first with { BlockIds = [firstBlock.BlockId] });

        Assert.Equal(original, replay);
        Assert.Equal(PublishStatus.CommitMismatch, changedManifest.Status);
        Assert.Equal(PublishStatus.CommitMismatch, changedBase.Status);
        Assert.Equal(PublishStatus.CommitMismatch, changedBlocks.Status);
        Assert.Equal(next.Revision, await store.GetHeadAsync(_ownerId, dataset));
        var firstPage = await store.ListRevisionsAsync(_ownerId, dataset, afterSequence: 0, limit: 1);
        Assert.Equal(original.Revision, Assert.Single(firstPage));
        var secondPage = await store.ListRevisionsAsync(_ownerId, dataset, afterSequence: 1, limit: 1);
        Assert.Equal(next.Revision, Assert.Single(secondPage));
        Assert.Empty(await store.ListRevisionsAsync(_ownerId, dataset, afterSequence: 2, limit: 1));
    }

    [Fact]
    public async Task StageBlockAsync_ReplayedBlock_DoesNotReplaceTheOriginalBytes()
    {
        var store = await OpenStoreAsync();
        var dataset = await store.CreateDatasetAsync(_ownerId);
        var block = Block();
        await StageAsync(store, dataset, block);
        await StageAsync(store, dataset, block);

        Assert.Equal(BlockWriteStatus.BlockMismatch, await store.StageBlockAsync(_ownerId, dataset,
            block with { Ciphertext = [0xAA] }));
        Assert.Equal(BlockWriteStatus.BlockMismatch, await store.StageBlockAsync(_ownerId, dataset,
            block with { KeyEpoch = block.KeyEpoch + 1 }));

        await store.PublishAsync(_ownerId, dataset, Submission(parentCommitId: null, block.BlockId));
        var read = Assert.IsType<EncryptedBlock>(await store.ReadBlockAsync(_ownerId, dataset, block.BlockId));
        Assert.Equal(block.KeyEpoch, read.KeyEpoch);
        Assert.Equal(block.Ciphertext.ToArray(), read.Ciphertext.ToArray());
    }

    [Fact]
    public async Task DatasetScope_WrongOwnerOrForeignBlock_IsRejected()
    {
        var store = await OpenStoreAsync();
        var dataset = await store.CreateDatasetAsync(_ownerId);
        var secondDataset = await store.CreateDatasetAsync(_ownerId);
        var anotherOwner = Guid.NewGuid();
        var block = Block();
        await StageAsync(store, dataset, block);
        var submission = Submission(parentCommitId: null, block.BlockId);
        await store.PublishAsync(_ownerId, dataset, submission);

        Assert.Equal(BlockWriteStatus.DatasetNotFound, await store.StageBlockAsync(anotherOwner, dataset, block));
        Assert.Equal(PublishStatus.DatasetNotFound, (await store.PublishAsync(anotherOwner, dataset, submission)).Status);
        Assert.Equal(PublishStatus.MissingBlocks, (await store.PublishAsync(_ownerId, secondDataset, submission)).Status);
        Assert.Null(await store.GetHeadAsync(anotherOwner, dataset));
        Assert.Empty(await store.ListRevisionsAsync(anotherOwner, dataset, afterSequence: 0, limit: 1));
        Assert.Null(await store.ReadRevisionAsync(anotherOwner, dataset, sequence: 1));
        Assert.Null(await store.ReadBlockAsync(anotherOwner, dataset, block.BlockId));
        Assert.Null(await store.ReadBlockAsync(_ownerId, secondDataset, block.BlockId));
    }

    [Fact]
    public async Task Schema_RejectsCrossDatasetBlockReferenceWithForeignKey()
    {
        var store = await OpenStoreAsync();
        var dataset = await store.CreateDatasetAsync(_ownerId);
        var secondDataset = await store.CreateDatasetAsync(_ownerId);
        var local = Block();
        var foreign = Block();
        await StageAsync(store, dataset, local);
        await StageAsync(store, secondDataset, foreign);
        await store.PublishAsync(_ownerId, dataset, Submission(parentCommitId: null, local.BlockId));

        await using var connection = CreateConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO SyncRevisionBlocks (DatasetId, Sequence, BlockId) VALUES ($dataset, 1, $block);";
        command.Parameters.AddWithValue("$dataset", dataset);
        command.Parameters.AddWithValue("$block", foreign.BlockId);
        var error = await Assert.ThrowsAsync<SqliteException>(() => command.ExecuteNonQueryAsync());
        const int foreignKeyConstraint = 787;
        Assert.Equal(foreignKeyConstraint, error.SqliteExtendedErrorCode);
    }

    [Fact]
    public async Task ReadRevisionAsync_PersistedCiphertext_CanBeDecryptedByTheClient()
    {
        var store = await OpenStoreAsync();
        var dataset = await store.CreateDatasetAsync(_ownerId);
        var key = LayeredEncryption.GenerateKey();
        var plaintext = "Synthetic health record for the synchronization test."u8.ToArray();
        var manifest = "Synthetic client manifest."u8.ToArray();
        var block = new EncryptedBlock(Guid.NewGuid(), KeyEpoch: 1,
            Ciphertext: ImmutableArray.CreateRange(LayeredEncryption.Encrypt(key, plaintext)));
        var submission = Submission(parentCommitId: null, block.BlockId) with
        {
            Manifest = ImmutableArray.CreateRange(LayeredEncryption.Encrypt(key, manifest)),
        };
        try
        {
            await StageAsync(store, dataset, block);
            await store.PublishAsync(_ownerId, dataset, submission);
            var reopened = await OpenStoreAsync();
            var read = Assert.IsType<StoredRevision>(await reopened.ReadRevisionAsync(_ownerId, dataset, sequence: 1));
            var readBlock = Assert.IsType<EncryptedBlock>(await reopened.ReadBlockAsync(_ownerId, dataset,
                Assert.Single(read.BlockIds)));

            Assert.Equal(submission.Manifest.ToArray(), read.Manifest.ToArray());
            Assert.Equal(block.Ciphertext.ToArray(), readBlock.Ciphertext.ToArray());
            Assert.Equal(manifest, LayeredEncryption.Decrypt(key, read.Manifest.AsSpan()));
            Assert.Equal(plaintext, LayeredEncryption.Decrypt(key, readBlock.Ciphertext.AsSpan()));
            Assert.True((await File.ReadAllBytesAsync(DatabasePath)).AsSpan().IndexOf(plaintext) < 0);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    [Fact]
    public async Task Operations_EmptyIdentifiersOrOversizedPayload_AreRejected()
    {
        var store = await OpenStoreAsync();
        var dataset = await store.CreateDatasetAsync(_ownerId);
        await Assert.ThrowsAsync<ArgumentException>(() => store.CreateDatasetAsync(Guid.Empty));
        await Assert.ThrowsAsync<ArgumentException>(() => store.ReadBlockAsync(_ownerId, Guid.Empty, Guid.NewGuid()));
        var oversized = ImmutableArray.CreateRange(new byte[SynchronizationStore.MaxCiphertextBytes + 1]);
        await Assert.ThrowsAsync<ArgumentException>(() => store.StageBlockAsync(_ownerId, dataset,
            Block() with { Ciphertext = oversized }));
        var duplicateBlock = Guid.NewGuid();
        await Assert.ThrowsAsync<ArgumentException>(() => store.PublishAsync(_ownerId, dataset,
            Submission(parentCommitId: null, duplicateBlock, duplicateBlock)));
    }

    private async Task<SynchronizationStore> OpenStoreAsync()
    {
        var store = new SynchronizationStore(DatabasePath);
        await store.InitializeAsync();
        return store;
    }

    private async Task StageAsync(SynchronizationStore store, Guid dataset, EncryptedBlock block) =>
        Assert.Equal(BlockWriteStatus.Staged, await store.StageBlockAsync(_ownerId, dataset, block));

    private static EncryptedBlock Block() => new(Guid.NewGuid(), KeyEpoch: 1, Ciphertext: [0xD1]);

    private static RevisionSubmission Submission(Guid? parentCommitId, params Guid[] blockIds) =>
        new(Guid.NewGuid(), parentCommitId, KeyEpoch: 1, Manifest: [0xD2], BlockIds: ImmutableArray.CreateRange(blockIds));

    private SqliteConnection CreateConnection() => new(new SqliteConnectionStringBuilder
    {
        DataSource = DatabasePath, ForeignKeys = true,
    }.ToString());

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
    }
}
