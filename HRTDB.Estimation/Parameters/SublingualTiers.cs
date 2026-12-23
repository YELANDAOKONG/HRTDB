namespace HRTDB.Estimation.Parameters;

internal sealed record SublingualTiers(double Quick, double Casual, double Standard, double Strict)
{
    public double FractionAt(decimal minutes) => minutes switch
    {
        >= 15 => Strict,
        >= 10 => Standard,
        >= 5 => Casual,
        _ => Quick,
    };
}
