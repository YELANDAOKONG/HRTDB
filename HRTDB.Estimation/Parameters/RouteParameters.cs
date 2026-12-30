using HRTDB.Domain.Enums;
using HRTDB.Estimation.Core;

namespace HRTDB.Estimation.Parameters;

/// <summary>Apparent population priors. Rates are per hour and lag is in hours.
/// For patches, FastRate is the loaded-mass absorption rate. A daily release rate sets it to zero at evaluation.</summary>
public sealed record RouteParameters(string CompoundCode, EstimationTarget Target, RouteOfAdministration Route,
    double FastFraction, double FastRate, double SlowRate, double HydrolysisRate,
    double EliminationRate, double FastExposure, double SlowExposure, double FastLagHours,
    double LitersPerKg, string Source, string? BrandName = null, decimal? StrengthMg = null,
    MedicationDoseUnit? StrengthUnit = null, decimal? PatchReleaseMcgPerDay = null)
{
    /// <summary>Absolute apparent volume in liters. When set, LitersPerKg is unused.</summary>
    public double? FixedVolumeLiters { get; init; }

    /// <summary>Default time for an implant to release its full load at a constant rate.</summary>
    public double? DefaultImplantReleaseHours { get; init; }

    /// <summary>Defaults to the shared elimination rate.</summary>
    public double? FastEliminationRate { get; init; }

    /// <summary>Defaults to the fast transit rate, or zero for the swallowed sublingual branch.</summary>
    public double? SlowTransitRate { get; init; }

    /// <summary>Additional exposure on the swallowed branch, as a fraction of the full dose.</summary>
    public double SwallowedRecyclingExposure { get; init; }

    /// <summary>Requires an oil preparation; an ingredient-only dose without vehicle details is warned.</summary>
    public bool RequiresOilVehicle { get; init; }

    internal SublingualTiers? SublingualHoldTiers { get; init; }
}
