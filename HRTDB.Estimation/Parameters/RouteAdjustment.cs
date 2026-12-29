using HRTDB.Domain.Enums;
using HRTDB.Estimation.Core;

namespace HRTDB.Estimation.Parameters;

/// <summary>Manual, run-local changes to a supported compound and route, applied before lab calibration.</summary>
public sealed record RouteAdjustment(string CompoundCode, RouteOfAdministration Route, string Source)
{
    public Guid? MedicationId { get; init; }

    private const double MinimumMultiplier = .01;
    private const double MaximumMultiplier = 100;

    /// <summary>Scales both first-order input rates, or reservoir release for a layered gel.</summary>
    public double AbsorptionRateMultiplier { get; init; } = 1;
    public double HydrolysisRateMultiplier { get; init; } = 1;
    public double EliminationRateMultiplier { get; init; } = 1;
    public double ExposureMultiplier { get; init; } = 1;
    /// <summary>Overrides the injectable fast fraction or sublingual mucosal fraction.</summary>
    public double? FastFraction { get; init; }
    public double GelPenetrationMultiplier { get; init; } = 1;
    public double GelSurfaceLossMultiplier { get; init; } = 1;

    internal bool IsValidFor(RouteParameters parameters, EstimationModel model)
    {
        var layeredGel = parameters.Route == RouteOfAdministration.TransdermalGel &&
            parameters.Target == EstimationTarget.Estradiol && model == EstimationModel.DualDepotWithLayeredGel;
        return !string.IsNullOrWhiteSpace(Source) && ValidMultiplier(AbsorptionRateMultiplier) &&
            ValidMultiplier(HydrolysisRateMultiplier) && ValidMultiplier(EliminationRateMultiplier) &&
            ValidMultiplier(ExposureMultiplier) && ValidMultiplier(GelPenetrationMultiplier) &&
            ValidMultiplier(GelSurfaceLossMultiplier) &&
            (FastFraction is null || FastFraction is >= 0 and <= 1 && parameters.SlowRate > 0 &&
                (ParameterCatalog.IsDepot(Route) || Route == RouteOfAdministration.Sublingual)) &&
            (AbsorptionRateMultiplier == 1 || layeredGel || parameters.FastRate > 0 || parameters.SlowRate > 0) &&
            (HydrolysisRateMultiplier == 1 || parameters.HydrolysisRate > 0 || parameters.SlowTransitRate is > 0) &&
            (layeredGel || GelPenetrationMultiplier == 1 && GelSurfaceLossMultiplier == 1);
    }

    internal RouteParameters Apply(RouteParameters p) => p with
    {
        FastRate = p.FastRate * AbsorptionRateMultiplier,
        SlowRate = p.SlowRate * AbsorptionRateMultiplier,
        FastFraction = FastFraction ?? p.FastFraction,
        HydrolysisRate = p.HydrolysisRate * HydrolysisRateMultiplier,
        SlowTransitRate = p.SlowTransitRate * HydrolysisRateMultiplier,
        EliminationRate = p.EliminationRate * EliminationRateMultiplier,
        FastEliminationRate = p.FastEliminationRate * EliminationRateMultiplier,
    };

    private static bool ValidMultiplier(double value) => value is >= MinimumMultiplier and <= MaximumMultiplier;
}
