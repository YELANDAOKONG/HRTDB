namespace HRTDB.Domain.Enums;

/// <summary>
/// Type of a general (non-lab) physiological measurement.
/// Each <see cref="GeneralMeasurementRecord"/> stores a single value,
/// so compound readings such as blood pressure are recorded as separate entries
/// (e.g., <see cref="BloodPressureSystolic"/> + <see cref="BloodPressureDiastolic"/>
/// sharing the same timestamp).
/// </summary>
public enum GeneralMeasurementType
{
    // ── Cardiovascular ───────────────────────────────────────────────────────

    /// <summary>Systolic blood pressure (upper value), in mmHg.</summary>
    BloodPressureSystolic,

    /// <summary>Diastolic blood pressure (lower value), in mmHg.</summary>
    BloodPressureDiastolic,

    /// <summary>Heart rate / pulse, in beats per minute (bpm).</summary>
    HeartRate,

    /// <summary>Peripheral oxygen saturation (SpO₂), in %.</summary>
    BloodOxygen,

    // ── Metabolic ────────────────────────────────────────────────────────────

    /// <summary>Blood glucose level.</summary>
    BloodGlucose,

    // ── General ──────────────────────────────────────────────────────────────

    /// <summary>Body temperature.</summary>
    BodyTemperature,

    /// <summary>Body fat percentage, in %.</summary>
    BodyFatPercentage,

    /// <summary>Any other general measurement not covered above.</summary>
    Other
}
