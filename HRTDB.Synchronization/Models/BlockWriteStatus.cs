namespace HRTDB.Synchronization.Models;

public enum BlockWriteStatus
{
    Staged,
    DatasetNotFound,
    BlockMismatch,
}
