using HRTDB.Domain.Enums;

namespace HRTDB.Domain.UnitConversion;

/// <summary>
/// Provides unit conversion utilities for body measurement units:
/// <see cref="LengthUnit"/> (height) and <see cref="MassUnit"/> (weight).
/// </summary>
public static class MeasurementUnitConverter
{
    // ── Conversion constants ─────────────────────────────────────────────────

    /// <summary>
    /// 1 inch = 2.54 cm (exact, by international definition since 1959).
    /// </summary>
    private const decimal CmPerInch = 2.54m;

    /// <summary>
    /// 1 kg = 2.20462262184878 lb (exact conversion from SI definition).
    /// Rounded to 11 significant figures for <see cref="decimal"/> precision.
    /// </summary>
    private const decimal LbPerKg = 2.20462262184878m;

    // ── Length ───────────────────────────────────────────────────────────────

    /// <summary>Converts a length value between <see cref="LengthUnit"/> values.</summary>
    public static decimal ConvertLength(decimal value, LengthUnit from, LengthUnit to)
    {
        if (from == to) return value;

        return (from, to) switch
        {
            (LengthUnit.Centimeter, LengthUnit.Inch) => value / CmPerInch,
            (LengthUnit.Inch, LengthUnit.Centimeter) => value * CmPerInch,
            _ => throw new InvalidOperationException($"Unsupported length conversion: {from} → {to}")
        };
    }

    // ── Mass ─────────────────────────────────────────────────────────────────

    /// <summary>Converts a mass value between <see cref="MassUnit"/> values.</summary>
    public static decimal ConvertMass(decimal value, MassUnit from, MassUnit to)
    {
        if (from == to) return value;

        return (from, to) switch
        {
            (MassUnit.Kilogram, MassUnit.Pound) => value * LbPerKg,
            (MassUnit.Pound, MassUnit.Kilogram) => value / LbPerKg,
            _ => throw new InvalidOperationException($"Unsupported mass conversion: {from} → {to}")
        };
    }
}
