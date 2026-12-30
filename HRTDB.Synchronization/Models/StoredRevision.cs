using System.Collections.Immutable;

namespace HRTDB.Synchronization.Models;

public sealed record StoredRevision(
    RevisionHeader Header,
    ImmutableArray<byte> Manifest,
    ImmutableArray<Guid> BlockIds);
