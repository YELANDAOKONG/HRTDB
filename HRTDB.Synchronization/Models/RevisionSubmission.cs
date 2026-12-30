using System.Collections.Immutable;

namespace HRTDB.Synchronization.Models;

/// <summary>A ciphertext manifest and the unordered set of blocks it references.</summary>
public sealed record RevisionSubmission(
    Guid CommitId,
    Guid? ParentCommitId,
    long KeyEpoch,
    ImmutableArray<byte> Manifest,
    ImmutableArray<Guid> BlockIds);
