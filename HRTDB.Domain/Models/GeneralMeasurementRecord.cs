using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

/// <summary>
/// Records a single general physiological measurement (e.g., blood pressure,
/// heart rate, body temperature) at a point in time.
/// </summary>
/// <remarks>
/// Compound measurements that consist of two values (e.g., blood pressure)
/// are stored as two separate <see cref="GeneralMeasurementRecord"/> entries
/// sharing the same <see cref="Date"/> and <see cref="Time"/>.
/// <para/>
/// Timestamps use UTC <see cref="DateOnly"/> + optional <see cref="TimeOnly"/>.
/// </remarks>
public class GeneralMeasurementRecord
{
    /// <summary>Unique identifier for this measurement entry.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    // ── Timestamp ────────────────────────────────────────────────────────────

    /// <summary>UTC calendar date of the measurement.</summary>
    public DateOnly Date { get; set; }

    /// <summary>
    /// UTC time of the measurement.
    /// <c>null</c> when only the date is recorded.
    /// </summary>
    public TimeOnly? Time { get; set; }

    // ── Measurement ───────────────────────────────────────────────────────────

    /// <summary>The type of physiological measurement recorded.</summary>
    public GeneralMeasurementType Type { get; set; }

    /// <summary>Numeric measurement value.</summary>
    public decimal Value { get; set; }

    /// <summary>Unit in which <see cref="Value"/> is expressed.</summary>
    public GeneralMeasurementUnit Unit { get; set; }

    // ── Meta ──────────────────────────────────────────────────────────────────

    /// <summary>Optional free-text notes.</summary>
    public string? Notes { get; set; }
}
