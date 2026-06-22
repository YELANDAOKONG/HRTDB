namespace HRTDB.Domain.Enums;

/// <summary>
/// Unit of measurement used in a <see cref="GeneralMeasurementRecord"/>.
/// </summary>
public enum GeneralMeasurementUnit
{
    // ── Pressure ─────────────────────────────────────────────────────────────

    /// <summary>Millimetres of mercury (mmHg). Used for blood pressure.</summary>
    Mmhg,

    /// <summary>Kilopascals (kPa). Used for blood pressure in some European and clinical devices.</summary>
    KPa,

    // ── Rate ─────────────────────────────────────────────────────────────────

    /// <summary>Beats per minute (bpm). Used for heart rate.</summary>
    BeatsPerMinute,

    // ── Temperature ──────────────────────────────────────────────────────────

    /// <summary>Degrees Celsius (°C).</summary>
    Celsius,

    /// <summary>Degrees Fahrenheit (°F).</summary>
    Fahrenheit,

    // ── Ratio / proportion ────────────────────────────────────────────────────

    /// <summary>Percentage (%). Used for SpO₂, body fat, etc.</summary>
    Percentage,

    // ── Glucose ──────────────────────────────────────────────────────────────

    /// <summary>Millimoles per litre (mmol/L). SI unit for blood glucose.</summary>
    MmolPerL,

    /// <summary>Milligrams per decilitre (mg/dL). Used for blood glucose in US labs.</summary>
    MgPerDl
}
