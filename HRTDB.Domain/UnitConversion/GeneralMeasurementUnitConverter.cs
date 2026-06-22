using HRTDB.Domain.Enums;

namespace HRTDB.Domain.UnitConversion;

/// <summary>
/// Provides unit conversion utilities for <see cref="GeneralMeasurementUnit"/> values.
/// </summary>
/// <remarks>
/// Supported conversion families:
/// <list type="bullet">
///   <item>Pressure: <see cref="GeneralMeasurementUnit.Mmhg"/> ↔ <see cref="GeneralMeasurementUnit.KPa"/></item>
///   <item>Temperature: <see cref="GeneralMeasurementUnit.Celsius"/> ↔ <see cref="GeneralMeasurementUnit.Fahrenheit"/></item>
///   <item>Blood glucose: <see cref="GeneralMeasurementUnit.MmolPerL"/> ↔ <see cref="GeneralMeasurementUnit.MgPerDl"/></item>
///   <item>Same-unit pass-through for <see cref="GeneralMeasurementUnit.BeatsPerMinute"/> and <see cref="GeneralMeasurementUnit.Percentage"/>.</item>
/// </list>
/// </remarks>
public static class GeneralMeasurementUnitConverter
{
    // ── Conversion constants ─────────────────────────────────────────────────

    /// <summary>
    /// 1 mmHg = 101.325 / 760 kPa (exact, from the definition of standard atmosphere).
    /// ≈ 0.133322368421... kPa
    /// </summary>
    private const decimal MmhgToKPa = 101.325m / 760m;

    /// <summary>Glucose: 1 mmol/L = 18.0156 mg/dL (MW of glucose = 180.156 g/mol, × 0.1 for dL→L).</summary>
    private const decimal GlucoseMmolPerLToMgPerDl = 18.0156m;

    // ── Public API ───────────────────────────────────────────────────────────

    /// <summary>
    /// Converts <paramref name="value"/> from <paramref name="from"/> to <paramref name="to"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the two units are from different measurement families (e.g., pressure and temperature).
    /// </exception>
    public static decimal Convert(decimal value, GeneralMeasurementUnit from, GeneralMeasurementUnit to)
    {
        if (from == to) return value;

        return (from, to) switch
        {
            // ── Pressure ─────────────────────────────────────────────────────
            (GeneralMeasurementUnit.Mmhg, GeneralMeasurementUnit.KPa)
                => value * MmhgToKPa,

            (GeneralMeasurementUnit.KPa, GeneralMeasurementUnit.Mmhg)
                => value / MmhgToKPa,

            // ── Temperature ──────────────────────────────────────────────────
            // °F = °C × 9/5 + 32
            (GeneralMeasurementUnit.Celsius, GeneralMeasurementUnit.Fahrenheit)
                => value * 9m / 5m + 32m,

            // °C = (°F − 32) × 5/9
            (GeneralMeasurementUnit.Fahrenheit, GeneralMeasurementUnit.Celsius)
                => (value - 32m) * 5m / 9m,

            // ── Blood glucose ─────────────────────────────────────────────────
            (GeneralMeasurementUnit.MmolPerL, GeneralMeasurementUnit.MgPerDl)
                => value * GlucoseMmolPerLToMgPerDl,

            (GeneralMeasurementUnit.MgPerDl, GeneralMeasurementUnit.MmolPerL)
                => value / GlucoseMmolPerLToMgPerDl,

            // ── Incompatible ──────────────────────────────────────────────────
            _ => throw new InvalidOperationException(
                $"Cannot convert between {from} and {to}: the units belong to different " +
                $"measurement families or the conversion is undefined.")
        };
    }

    /// <summary>
    /// Returns true if the two units can be directly converted.
    /// </summary>
    public static bool CanConvert(GeneralMeasurementUnit from, GeneralMeasurementUnit to)
    {
        if (from == to) return true;
        return (from, to) switch
        {
            (GeneralMeasurementUnit.Mmhg,     GeneralMeasurementUnit.KPa)      => true,
            (GeneralMeasurementUnit.KPa,      GeneralMeasurementUnit.Mmhg)     => true,
            (GeneralMeasurementUnit.Celsius,  GeneralMeasurementUnit.Fahrenheit) => true,
            (GeneralMeasurementUnit.Fahrenheit, GeneralMeasurementUnit.Celsius) => true,
            (GeneralMeasurementUnit.MmolPerL, GeneralMeasurementUnit.MgPerDl)  => true,
            (GeneralMeasurementUnit.MgPerDl,  GeneralMeasurementUnit.MmolPerL) => true,
            _ => false
        };
    }
}
