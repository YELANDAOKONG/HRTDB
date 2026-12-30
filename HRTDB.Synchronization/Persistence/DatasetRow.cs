namespace HRTDB.Synchronization.Persistence;

internal sealed class DatasetRow
{
    public Guid Id { get; init; }
    public Guid OwnerId { get; init; }
    public long HeadSequence { get; init; }
    public Guid? HeadCommitId { get; init; }
}
