using HRTDB.Estimation.Core;

namespace HRTDB.Estimation.Calibration;

/// <summary>Numerical controls and evidence gates, not clinical reference values.</summary>
public sealed record CalibrationOptions
{
    /// <summary>Symmetric amplitude bounds in log space, from the reciprocal to this value.</summary>
    public double MaximumAmplitudeFold { get; init; } = 20;
    /// <summary>Symmetric depot rate bounds in log space, from the reciprocal to this value.</summary>
    public double MaximumAbsorptionFold { get; init; } = 4;
    public double LogResidualScale { get; init; } = .30;
    /// <summary>Minimum predicted exogenous contribution in output units. Null uses the hormone-specific default.</summary>
    public double? MinimumDrugContribution { get; init; }
    public TimeSpan SampleClusterWidth { get; init; } = TimeSpan.FromHours(6);
    public int MinimumAbsorptionClusters { get; init; } = 3;

    public CalibrationHistory History { get; init; } = CalibrationHistory.Retrospective;
    public RouteStrategy Routes { get; init; } = RouteStrategy.Shared;
    public FitFallback Fallback { get; init; } = FitFallback.Amplitude;
    public FitParameters Parameters { get; init; } = FitParameters.Amplitude;
    public double MaximumClearanceFold { get; init; } = 4;
    public int MinimumClusters { get; init; } = 3;
    public double IsolationFraction { get; init; } = 0.95;
    public double PriorLogSd { get; init; } = 0.5;
    public double CredibleMass { get; init; } = 0.95;
    public MipdOptions Mipd { get; init; } = new();
    public HybridMipdOptions HybridMipd { get; init; } = new();
    public EkfOptions Ekf { get; init; } = new();
    public OuKalmanOptions OuKalman { get; init; } = new();
    public FullBayesOptions FullBayes { get; init; } = new();
    public McmcOptions Mcmc { get; init; } = new();

    internal double MinimumContributionFor(EstimationTarget hormone) =>
        MinimumDrugContribution ?? (hormone == EstimationTarget.Estradiol ? 1 : 5);

    internal bool IsValid() =>
        Enum.IsDefined(History) &&
        Enum.IsDefined(Routes) &&
        Enum.IsDefined(Fallback) &&
        Enum.IsDefined(Parameters) &&
        MaximumClearanceFold is >= 1.01 and <= 20 &&
        MinimumClusters is >= 2 and <= 100 &&
        IsolationFraction is >= 0.51 and <= 1 &&
        PriorLogSd is >= 0.001 and <= 5 &&
        CredibleMass is >= 0.5 and <= 0.999 &&
        Mipd is { IsValid: true } &&
        HybridMipd is { IsValid: true } &&
        Ekf is { IsValid: true } &&
        OuKalman is { IsValid: true } &&
        FullBayes is { IsValid: true } &&
        Mcmc is { IsValid: true } &&
        MaximumAmplitudeFold is >= 1.01 and <= 100 &&
        MaximumAbsorptionFold is >= 1.01 and <= 20 && LogResidualScale is >= .01 and <= 2 &&
        (MinimumDrugContribution is null || MinimumDrugContribution is > 0 and < double.PositiveInfinity) &&
        SampleClusterWidth > TimeSpan.Zero && MinimumAbsorptionClusters >= 3;
}
