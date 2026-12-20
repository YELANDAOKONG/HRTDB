using System.ComponentModel.DataAnnotations;

namespace HRTDB.Domain.Models;

public abstract class TrackedRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }

    [ConcurrencyCheck]
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Archived rows remain available for history and explicit restoration.</summary>
    public DateTimeOffset? ArchivedAt { get; set; }
}
