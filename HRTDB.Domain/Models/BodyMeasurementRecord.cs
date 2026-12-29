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

    public decimal? Bust { get; set; }
    public LengthUnit? BustUnit { get; set; }

    public decimal? Underbust { get; set; }
    public LengthUnit? UnderbustUnit { get; set; }

    public decimal? Waist { get; set; }
    public LengthUnit? WaistUnit { get; set; }

    public decimal? Hips { get; set; }
    public LengthUnit? HipsUnit { get; set; }

    public string? Notes { get; set; }

    public bool HasValidMeasurements()
    {
        return (Height ?? Weight ?? Bust ?? Underbust ?? Waist ?? Hips) is not null &&
            Matches(Height, HeightUnit) && Matches(Weight, WeightUnit) &&
            Matches(Bust, BustUnit) && Matches(Underbust, UnderbustUnit) &&
            Matches(Waist, WaistUnit) && Matches(Hips, HipsUnit);

        static bool Matches<T>(decimal? value, T? unit) where T : struct, Enum =>
            value is null ? unit is null : value > 0 && unit.HasValue && Enum.IsDefined(unit.Value);
    }
}
