namespace HRTDB.Domain.Models;

/// <summary>A user-defined date to track for a profile, independent of journal entries.</summary>
public sealed class Milestone : TrackedRecord
{
    public required Guid ProfileId { get; init; }
    public required string Name { get; init; }

    /// <summary>A calendar date, which may be in the past or future, without a time or time zone.</summary>
    public required DateOnly Date { get; init; }

    public string? Notes { get; init; }
}
