using HRTDB.Domain.Enums;
using HRTDB.Estimation.Core;
using HRTDB.Estimation.Parameters;

namespace HRTDB.Estimation.Modeling;

// Sources: HRT-Recorder PKcore.swift (route input and superposition); see REFERENCES.md.
internal sealed record ModeledDose(Guid LogId, DateTimeOffset At, RouteParameters Parameters, double Amount,
    double? WearHours = null, GelApplication? Gel = null, RouteAdjustment? Adjustment = null, double TopicalExposure = 1,
    bool OpenWear = false, double? ImplantInputMgPerHour = null)
{
    private double ExposureMultiplier => (Adjustment?.ExposureMultiplier ?? 1) * TopicalExposure;

    public AppliedDoseParameters GetAppliedParameters(double depotAbsorption, double clearance)
    {
        var rateScale = RateScale(depotAbsorption);
        var effective = Parameters with
        {
            FastRate = Parameters.FastRate * rateScale,
            SlowRate = Parameters.SlowRate * rateScale,
            EliminationRate = Parameters.EliminationRate * clearance,
            FastEliminationRate = Parameters.FastEliminationRate * clearance,
        };
        var isPatch = effective.Route == RouteOfAdministration.TransdermalPatch;
        var constantPatchInput = isPatch && effective.FastRate == 0;
        return new(LogId, At, effective, ActiveMassMg: constantPatchInput ? null : Amount,
            PatchInputMgPerHour: constantPatchInput ? Amount : null, PatchWearHours: isPatch && !OpenWear ? WearHours : null,
            Gel: Gel?.Parameters, ExposureMultiplier: ExposureMultiplier, AdjustmentSource: Adjustment?.Source)
        {
            ImplantInputMgPerHour = ImplantInputMgPerHour,
            ImplantReleaseHours = ImplantInputMgPerHour.HasValue ? WearHours : null,
        };
    }

    public double ConcentrationAt(DateTimeOffset at, double depotAbsorption, double bodyWeightKg, double clearance = 1)
    {
        var hours = (at - At).TotalHours;
        if (hours <= 0)
        {
            return 0;
        }

        var p = clearance == 1 ? Parameters : Parameters with
        {
            EliminationRate = Parameters.EliminationRate * clearance,
            FastEliminationRate = Parameters.FastEliminationRate * clearance,
        };
        var rateScale = RateScale(depotAbsorption);
        var swallowedExposure = p.FastFraction < 1 ? p.SwallowedRecyclingExposure : 0;
        var amount = Gel is { } gel ? Amount * gel.FractionAt(hours, p.EliminationRate)
            : WearHours is { } wear
            ? (ImplantInputMgPerHour ?? Amount) * p.FastExposure * Kinetics.FiniteDelivery(hours, wear, p.FastRate, p.EliminationRate)
            : Amount * (p.FastFraction * p.FastExposure * Kinetics.Chain(hours - p.FastLagHours,
                p.FastRate * rateScale, p.HydrolysisRate, p.FastEliminationRate ?? p.EliminationRate)
                + ((1 - p.FastFraction) * p.SlowExposure + swallowedExposure) * Kinetics.Chain(hours,
                    p.SlowRate * rateScale, p.SlowTransitRate ?? (p.Route == RouteOfAdministration.Sublingual ? 0 : p.HydrolysisRate),
                    p.EliminationRate));

        var unitsPerMgPerLiter = p.Target switch
        {
            EstimationTarget.Estradiol => 1e6,
            EstimationTarget.Testosterone => 1e5,
            EstimationTarget.CyproteroneAcetate or EstimationTarget.Bicalutamide => 1e3,
            _ => throw new ArgumentOutOfRangeException(nameof(Parameters)),
        };
        var volumeLiters = p.FixedVolumeLiters ?? p.LitersPerKg * bodyWeightKg;
        return amount * ExposureMultiplier * unitsPerMgPerLiter / volumeLiters;
    }

    private double RateScale(double depotAbsorption) => ParameterCatalog.IsDepot(Parameters.Route) ? depotAbsorption : 1;
}
