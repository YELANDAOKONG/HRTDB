namespace HRTDB.Estimation.Calibration;

public sealed record FullBayesOptions
{
    public int Draws { get; init; } = 2048;
    public int Seed { get; init; } = 42;
    public double DriftSdPerYear { get; init; } = 0.1;

    internal bool IsValid => Draws is >= 64 and <= 100000 &&
        Seed is >= 0 and <= 2147483647 &&
        DriftSdPerYear is >= 0 and <= 2;
}
