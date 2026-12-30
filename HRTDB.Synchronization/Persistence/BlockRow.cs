namespace HRTDB.Synchronization.Persistence;

internal sealed class BlockRow
{
    public Guid DatasetId { get; init; }
    public Guid BlockId { get; init; }
    public long KeyEpoch { get; init; }
    public required byte[] Ciphertext { get; init; }
}
