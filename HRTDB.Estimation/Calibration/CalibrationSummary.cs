using System.Collections.Immutable;

namespace HRTDB.Estimation.Calibration;

public sealed record CalibrationSummary(ImmutableArray<ParameterEstimate> Estimates,
    string? FallbackReason = null, double? EffectiveSamples = null, double? AcceptanceRate = null,
    double? MaximumRHat = null, double? DriftPerYear = null, bool? Converged = null);
