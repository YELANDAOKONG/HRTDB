namespace HRTDB.Domain.Models;

/// <summary>
/// Records a user's daily journal entry and optional mood score.
/// </summary>
public class JournalRecord
{
    /// <summary>Unique identifier for this journal entry.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    // ── Timestamp ────────────────────────────────────────────────────────────

    /// <summary>UTC calendar date of the journal entry.</summary>
    public DateOnly Date { get; set; }

    /// <summary>
    /// UTC time of the journal entry.
    /// <c>null</c> when only the date is recorded.
    /// </summary>
    public TimeOnly? Time { get; set; }

    // ── Content ──────────────────────────────────────────────────────────────

    /// <summary>Optional title for the journal entry.</summary>
    public string? Title { get; set; }

    /// <summary>
    /// Represents the mood state as a value from 0.0 to 1.0.
    /// (e.g., 0.0 = extremely negative/worst, 1.0 = extremely positive/best).
    /// <c>null</c> if no mood was recorded for this entry.
    /// </summary>
    public double? MoodScore { get; set; }

    /// <summary>Free-text content of the journal entry.</summary>
    public string? Content { get; set; }
}
