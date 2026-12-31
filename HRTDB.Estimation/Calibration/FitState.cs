namespace HRTDB.Estimation.Calibration;

internal sealed record FitState(double[] Mean, CalibrationSummary Summary)
{
    internal static FitState Create(FitProblem problem, double[] mean, double[]? lower = null, double[]? upper = null)
    {
        var estimates = problem.Active.Where(i => i < mean.Length - 1).Select(i =>
            new ParameterEstimate(problem.Routes[i / 3], (i % 3) switch
            {
                0 => "Amplitude",
                1 => "Absorption",
                _ => "Clearance",
            }, Math.Exp(mean[i]), lower is null ? null : Math.Exp(lower[i]), upper is null ? null : Math.Exp(upper[i])));
        return new(mean, new([.. estimates], DriftPerYear: problem.Limits[^1] > 0 ? mean[^1] : null));
    }
}
