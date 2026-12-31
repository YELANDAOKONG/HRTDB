namespace HRTDB.Estimation.Calibration;

public sealed record EkfOptions
{
    public double ProcessSdPerDay { get; init; } = 0.02;

    internal bool IsValid => ProcessSdPerDay is >= 0 and <= 1;
}
