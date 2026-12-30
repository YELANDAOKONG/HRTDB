using HRTDB.Domain.Models;

namespace HRTDB.Estimation.Parameters;

internal sealed record SublingualTiers(double Quick, double Casual, double Standard, double Strict)
{
    public double FractionAt(decimal minutes)
    {
        var quick = SublingualDetails.Quick.DurationMinutes;
        var casual = SublingualDetails.Casual.DurationMinutes;
        var standard = SublingualDetails.Standard.DurationMinutes;
        var strict = SublingualDetails.Strict.DurationMinutes;
        if (minutes <= quick)
        {
            return Quick;
        }
        if (minutes < casual)
        {
            return Interpolate(quick, casual, Quick, Casual);
        }
        if (minutes < standard)
        {
            return Interpolate(casual, standard, Casual, Standard);
        }
        if (minutes < strict)
        {
            return Interpolate(standard, strict, Standard, Strict);
        }
        return Strict;

        double Interpolate(decimal start, decimal end, double lower, double upper)
        {
            var progress = (double)((minutes - start) / (end - start));
            return lower + progress * (upper - lower);
        }
    }
}
