namespace HRTDB.Estimation.Core;

/// <summary>Experimental post-processing assumptions from Transmtf personalModel.ts.</summary>
public sealed record CpaInteractionOptions
{
    public bool ApplyEstradiolAmplitudeToCpa { get; init; }
    public bool ApplyCpaInhibitionToEstradiol { get; init; }
    public double MaximumInhibition { get; init; } = .20;
    public double HalfMaxNgPerMl { get; init; } = 50;
    public double HillExponent { get; init; } = 1;

    internal bool IsValid => MaximumInhibition is >= 0 and < 1 && HalfMaxNgPerMl is > 0 and < double.PositiveInfinity &&
        HillExponent is > 0 and <= 10;
}
