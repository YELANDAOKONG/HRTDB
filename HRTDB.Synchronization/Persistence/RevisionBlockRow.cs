namespace HRTDB.Synchronization.Persistence;

internal sealed class RevisionBlockRow
{
    public Guid DatasetId { get; init; }
    public long Sequence { get; init; }
    public Guid BlockId { get; init; }
}
