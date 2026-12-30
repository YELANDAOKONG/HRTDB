namespace HRTDB.Estimation.Parameters;

/// <summary>Per-ingredient inputs after model selection, run-local changes and depot calibration.
/// Patches report either ActiveMassMg or PatchInputMgPerHour. PatchWearHours stays null for open wear.
/// The run-wide amplitude is reported separately on the result.</summary>
public sealed record AppliedDoseParameters(Guid LogId, DateTimeOffset At, RouteParameters Route,
    double? ActiveMassMg, double? PatchInputMgPerHour, double? PatchWearHours, AppliedGelParameters? Gel,
    double ExposureMultiplier, string? AdjustmentSource)
{
    /// <summary>Implant load divided by its full release duration, before exposure scaling.</summary>
    public double? ImplantInputMgPerHour { get; init; }

    /// <summary>Actual modeled delivery window in hours, capped by a known removal.</summary>
    public double? ImplantReleaseHours { get; init; }
}
