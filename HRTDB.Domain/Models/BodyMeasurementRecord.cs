using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

/// <summary>
/// Records a body height and/or weight measurement at a point in time.
/// Either or both measurements may be recorded; fields are nullable to allow
/// recording only one value per entry.
/// </summary>
/// <remarks>
/// Timestamps use UTC <see cref="DateOnly"/> + optional <see cref="TimeOnly"/>.
/// </remarks>
public class BodyMeasurementRecord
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

    // ── Height ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Measured height value.
    /// <c>null</c> if height was not recorded in this entry.
    /// </summary>
    public decimal? Height { get; set; }

    /// <summary>
    /// Unit for <see cref="Height"/>.
    /// Should be <c>null</c> when <see cref="Height"/> is <c>null</c>.
    /// </summary>
    public LengthUnit? HeightUnit { get; set; }

    // ── Weight ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Measured weight / body mass value.
    /// <c>null</c> if weight was not recorded in this entry.
    /// </summary>
    public decimal? Weight { get; set; }

    /// <summary>
    /// Unit for <see cref="Weight"/>.
    /// Should be <c>null</c> when <see cref="Weight"/> is <c>null</c>.
    /// </summary>
    public MassUnit? WeightUnit { get; set; }

    // ── Meta ──────────────────────────────────────────────────────────────────

    /// <summary>Optional free-text notes.</summary>
    public string? Notes { get; set; }
}
