namespace HRTDB.Synchronization.Models;

public sealed record RevisionHeader(long Sequence, Guid CommitId, Guid? ParentCommitId, long KeyEpoch);
