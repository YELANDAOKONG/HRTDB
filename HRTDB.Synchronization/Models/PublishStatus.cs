namespace HRTDB.Synchronization.Models;

public enum PublishStatus
{
    Published,
    DatasetNotFound,
    Conflict,
    CommitMismatch,
    MissingBlocks,
}
