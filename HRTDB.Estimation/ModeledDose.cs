using HRTDB.Domain.Enums;

namespace HRTDB.Estimation;

// Sources: HRT-Recorder PKcore.swift (route input and superposition); see REFERENCES.md.
internal sealed record ModeledDose(DateTimeOffset At, RouteParameters Parameters, double Amount, double WearHours = 0,
    GelApplication? Gel = null)
{
    public double ConcentrationAt(DateTimeOffset at, double depotAbsorption, double bodyWeightKg)
    {
        var hours = (at - At).TotalHours;
        if (hours <= 0)
        {
            return 0;
        }

        var p = Parameters;
        var rateScale = ParameterCatalog.IsDepot(p.Route) ? depotAbsorption : 1;
        var amount = Gel is { } gel ? Amount * gel.FractionAt(hours, p.EliminationRate)
            : p.Route == RouteOfAdministration.TransdermalPatch
            ? Amount * p.FastExposure * Kinetics.Infusion(hours, WearHours, p.EliminationRate)
            : Amount * (p.FastFraction * p.FastExposure * Kinetics.Chain(hours - p.FastLagHours,
                p.FastRate * rateScale, p.HydrolysisRate, p.EliminationRate)
                + (1 - p.FastFraction) * p.SlowExposure * Kinetics.Chain(hours, p.SlowRate * rateScale,
                    p.Route == RouteOfAdministration.Sublingual ? 0 : p.HydrolysisRate, p.EliminationRate));

        var unitsPerMgPerLiter = p.Hormone == Hormone.Estradiol ? 1e6 : 1e5;
        return amount * unitsPerMgPerLiter / p.LitersPerKg / bodyWeightKg;
    }
}
