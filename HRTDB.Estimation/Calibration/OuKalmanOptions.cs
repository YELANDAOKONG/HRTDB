namespace HRTDB.Estimation.Calibration;

public sealed record OuKalmanOptions
{
    public double MemoryDays { get; init; } = 60;

    internal bool IsValid => MemoryDays is >= 0.01 and <= 10000;
}
