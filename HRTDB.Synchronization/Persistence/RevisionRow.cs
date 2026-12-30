namespace HRTDB.Synchronization.Persistence;

internal sealed class RevisionRow
{
    public Guid DatasetId { get; init; }
    public long Sequence { get; init; }
    public Guid CommitId { get; init; }
    // A retained checkpoint can outlive the parent it names.
    public Guid? ParentCommitId { get; init; }
    public long KeyEpoch { get; init; }
    public required byte[] Manifest { get; init; }
}
