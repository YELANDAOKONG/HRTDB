namespace HRTDB.Estimation.Calibration;

public sealed record MipdOptions
{
    public int Iterations { get; init; } = 32;

    internal bool IsValid => Iterations is >= 1 and <= 200;
}
