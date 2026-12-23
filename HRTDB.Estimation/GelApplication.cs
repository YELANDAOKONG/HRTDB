namespace HRTDB.Estimation;

// Source: Transmtf pk.ts, resolveGelKinetics and gel3CompCentralAmount. We use the
// repeated-root-safe chain kernel and do not extrapolate to genital skin.
internal sealed record GelApplication(double Penetration, double SurfaceLoss, double Release, double WashHours)
{
    public static GelApplication Resolve(LayeredGelParameters p, double area, double dose, double siteFactor, double wash)
    {
        var halfSaturation = .008 * (double)p.StrengthMgPerGram;
        var referenceDensity = p.ReferenceDoseMg / p.ReferenceAreaCm2;
        var density = dose / area;
        var densityFactor = Math.Clamp((1 + referenceDensity / halfSaturation) / (1 + density / halfSaturation), .5, 2);
        return new(p.PenetrationRate * siteFactor * densityFactor, p.SurfaceLossRate, p.ReservoirReleaseRate, wash);
    }

    public double FractionAt(double hours, double elimination)
    {
        var surface = Penetration + SurfaceLoss;
        var contact = Math.Min(hours, WashHours);
        var central = Penetration / surface * Kinetics.Chain(contact, surface, Release, elimination);
        if (hours <= WashHours)
        {
            return central;
        }

        var remaining = hours - WashHours;
        var reservoir = Penetration * Kinetics.IntegratedExponential(surface, Release, contact);
        return central * Math.Exp(-elimination * remaining) + reservoir * Kinetics.Chain(remaining, Release, 0, elimination);
    }
}
