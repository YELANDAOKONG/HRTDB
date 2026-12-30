namespace HRTDB.Synchronization.Models;

public sealed record PublishResult(PublishStatus Status, RevisionHeader? Revision = null);
