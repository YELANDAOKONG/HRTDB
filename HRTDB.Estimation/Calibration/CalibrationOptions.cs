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

    internal double MinimumContributionFor(EstimationTarget hormone) =>
        MinimumDrugContribution ?? (hormone == EstimationTarget.Estradiol ? 1 : 5);

    internal bool IsValid() => MaximumAmplitudeFold is >= 1.01 and <= 100 &&
        MaximumAbsorptionFold is >= 1.01 and <= 20 && LogResidualScale is >= .01 and <= 2 &&
        (MinimumDrugContribution is null || MinimumDrugContribution is > 0 and < double.PositiveInfinity) &&
        SampleClusterWidth > TimeSpan.Zero && MinimumAbsorptionClusters >= 3;
}
