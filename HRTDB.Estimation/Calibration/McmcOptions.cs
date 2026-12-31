namespace HRTDB.Estimation.Calibration;

public sealed record McmcOptions
{
    public int Draws { get; init; } = 2000;
    public int Warmup { get; init; } = 500;
    public int Seed { get; init; } = 42;
    public double ProposalSd { get; init; } = 0.12;
    public int MaxEvaluations { get; init; } = 100000;

    internal bool IsValid => Draws is >= 64 and <= 100000 &&
        Warmup is >= 0 and <= 50000 &&
        Seed is >= 0 and <= 2147483647 &&
        ProposalSd is >= 0.001 and <= 2 &&
        MaxEvaluations is >= 128 and <= 500000;
}
