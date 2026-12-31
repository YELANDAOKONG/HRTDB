namespace HRTDB.Estimation.Calibration;

public sealed record HybridMipdOptions
{
    public int Iterations { get; init; } = 32;
    public double MemoryDays { get; init; } = 60;

    internal bool IsValid => Iterations is >= 1 and <= 200 &&
        MemoryDays is >= 0.01 and <= 10000;
}
