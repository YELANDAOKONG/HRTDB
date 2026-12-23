using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

/// <summary>
/// Records height, weight and body circumferences at a point in time.
/// Measurements are optional individually to allow
/// recording only one value per entry.
/// </summary>
/// <remarks>
/// Timestamps use UTC <see cref="DateOnly"/> + optional <see cref="TimeOnly"/>.
/// </remarks>
public class BodyMeasurementRecord : TrackedRecord
{
    public Guid ProfileId { get; init; }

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

    /// <summary>All circumferences in this reading use the same unit.</summary>
    public decimal? Bust { get; set; }
    public decimal? Underbust { get; set; }
    public decimal? Waist { get; set; }
    public decimal? Hips { get; set; }
    public LengthUnit? CircumferenceUnit { get; set; }

    public string? Notes { get; set; }
}
