using HRTDB.Domain.Enums;

namespace HRTDB.Estimation;

/// <summary>Apparent population priors, not prescribing parameters. Rates are per hour; lag is in hours.</summary>
public sealed record RouteParameters(string CompoundCode, Hormone Hormone, RouteOfAdministration Route,
    double FastFraction, double FastRate, double SlowRate, double HydrolysisRate,
    double EliminationRate, double FastExposure, double SlowExposure, double FastLagHours,
    double LitersPerKg, string Source, string? BrandName = null, decimal? StrengthMg = null,
    MedicationDoseUnit? StrengthUnit = null, decimal? PatchReleaseMcgPerDay = null);
