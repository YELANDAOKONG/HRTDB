using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

/// <summary>
/// Records a single administration event of a medication.
/// </summary>
/// <remarks>
/// Timestamps use UTC <see cref="DateOnly"/> + optional <see cref="TimeOnly"/>.
/// When the exact time is unknown, <see cref="Time"/> is <c>null</c> and
/// <see cref="IsTimestampEstimated"/> should be set to <c>true</c>.
/// Similarly, use <see cref="IsDoseEstimated"/> when the exact dose was not measured
/// (e.g., a forgotten or reconstructed entry).
/// </remarks>
public class MedicationLog
{
    /// <summary>Unique identifier for this log entry.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Reference to the <see cref="Medication"/> that was administered.
    /// </summary>
    public Guid MedicationId { get; set; }

    // ── Timestamp ────────────────────────────────────────────────────────────

    /// <summary>UTC calendar date on which the medication was taken.</summary>
    public DateOnly Date { get; set; }

    /// <summary>
    /// UTC time of administration.
    /// <c>null</c> when only the date is known or when the time was not recorded.
    /// </summary>
    public TimeOnly? Time { get; set; }

    /// <summary>
    /// <c>true</c> if the recorded date/time is an approximation rather than
    /// the precise moment of administration (e.g., the user forgot and is
    /// reconstructing from memory).
    /// </summary>
    public bool IsTimestampEstimated { get; set; }

    // ── Dose ─────────────────────────────────────────────────────────────────

    /// <summary>Numeric dose administered.</summary>
    public decimal Dose { get; set; }

    /// <summary>Unit corresponding to <see cref="Dose"/>.</summary>
    public MedicationDoseUnit DoseUnit { get; set; }

    /// <summary>
    /// <c>true</c> if the recorded dose is an approximation rather than a
    /// precisely measured amount (e.g., the user forgot the exact quantity).
    /// </summary>
    public bool IsDoseEstimated { get; set; }

    // ── Administration ───────────────────────────────────────────────────────

    /// <summary>Route by which the medication was administered.</summary>
    public RouteOfAdministration Route { get; set; }

    /// <summary>Optional free-text notes for this log entry.</summary>
    public string? Notes { get; set; }
}
