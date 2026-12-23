using HRTDB.Estimation.Parameters;

namespace HRTDB.Estimation.Modeling;

// Source: Transmtf pk.ts, resolveGelKinetics and gel3CompCentralAmount. We use the
// repeated-root-safe chain kernel and do not extrapolate to genital skin.
internal sealed record GelApplication(AppliedGelParameters Parameters)
{
    public static GelApplication Resolve(LayeredGelParameters p, double area, double dose, double siteFactor,
        double? wash, RouteAdjustment? adjustment)
    {
        var halfSaturation = .008 * (double)p.StrengthMgPerGram;
        var referenceDensity = p.ReferenceDoseMg / p.ReferenceAreaCm2;
        var density = dose / area;
        var densityFactor = Math.Clamp((1 + referenceDensity / halfSaturation) / (1 + density / halfSaturation), .5, 2);
        return new(new AppliedGelParameters(p, area, p.PenetrationRate * siteFactor * densityFactor * (adjustment?.GelPenetrationMultiplier ?? 1),
            p.SurfaceLossRate * (adjustment?.GelSurfaceLossMultiplier ?? 1),
            p.ReservoirReleaseRate * (adjustment?.AbsorptionRateMultiplier ?? 1), wash));
    }

    public double FractionAt(double hours, double elimination)
    {
        var surface = Parameters.PenetrationRate + Parameters.SurfaceLossRate;
        var release = Parameters.ReservoirReleaseRate;
        var contact = Math.Min(hours, Parameters.WashAfterHours ?? hours);
        var central = Parameters.PenetrationRate / surface * Kinetics.Chain(contact, surface, release, elimination);
        if (hours <= contact)
        {
            return central;
        }

        var remaining = hours - contact;
        var reservoir = Parameters.PenetrationRate * Kinetics.IntegratedExponential(surface, release, contact);
        return central * Math.Exp(-elimination * remaining) + reservoir * Kinetics.Chain(remaining, release, 0, elimination);
    }
}
