using HRTDB.Estimation.Core;
using HRTDB.Estimation.Diagnostics;
using HRTDB.Estimation.Modeling;

namespace HRTDB.Estimation.Calibration;

// Sources: Transmtf mipd.ts and Featherline PkCalibrationSolver.kt (Student-t log residuals);
// Oyama estimators.ts and HRT-Recorder PKcore.swift (time clusters and minimum evidence).
// The bounded profile search and its diagnostic thresholds are HRTDB engineering choices.
internal static class CalibrationSolver
{
    private const int GridIntervals = 48;
    private const double StudentDegreesOfFreedom = 4;
    private const double RelativeLossSupport = 3.84;
    private const double MinimumPredictedForLog = 1e-100;
    private const double BoundTolerance = 1e-6;
    private static readonly double _maximumSupportedLogWidth = Math.Log(4);

    public static CalibrationFit Fit(EstimationRequest request, DoseHistory history, IEnumerable<LabDiagnostic> diagnostics)
    {
        var method = request.Calibration;
        if (method == CalibrationMethod.None)
        {
            return new(CalibrationStatus.NotRequested);
        }

        var samples = diagnostics.Where(sample => sample.Disposition == LabDisposition.Used).ToArray();
        if (samples.Length == 0)
        {
            return new(CalibrationStatus.NoInformativeSamples, AbsorptionEvidence: method == CalibrationMethod.AmplitudeAndAbsorption
                ? AbsorptionDiagnostic.NoInformativeSamples : AbsorptionDiagnostic.NotRequested);
        }

        var options = request.CalibrationOptions;
        var baseline = request.Baseline.GetValueOrDefault();
        var amplitudeLimit = Math.Log(options.MaximumAmplitudeFold);
        var absorptionLimit = Math.Log(options.MaximumAbsorptionFold);
        var amplitudeIntervals = Math.Max(GridIntervals, (int)Math.Ceiling(2 * amplitudeLimit / options.LogResidualScale));
        var observed = samples.Select(sample => Math.Log(sample.Observed!.Value - baseline)).ToArray();
        var (weights, clusters) = ClusterWeights(samples, options.SampleClusterWidth);
        var amplitudeOnly = Profile(0);
        if (method == CalibrationMethod.Amplitude)
        {
            return MakeFit(CalibrationStatus.AmplitudeFitted, amplitudeOnly.Amplitude, 0, AbsorptionDiagnostic.NotRequested);
        }

        if (clusters < options.MinimumAbsorptionClusters)
        {
            return Fallback(AbsorptionDiagnostic.TooFewIndependentSamples);
        }

        if (!samples.Any(sample => history.HasDepotContributionAt(sample.CollectedAt!.Value)))
        {
            return Fallback(AbsorptionDiagnostic.NoDepotContribution);
        }

        var points = new (double LogRate, double Amplitude, double Loss)[GridIntervals + 1];
        for (var i = 0; i < points.Length; i++)
        {
            var logRate = GridPoint(i, absorptionLimit);
            var (amplitude, loss) = Profile(logRate);
            points[i] = (logRate, amplitude, loss);
        }

        var best = points.MinBy(point => point.Loss);
        // This profile support check is a diagnostic, not a clinical confidence interval.
        var lossLimit = best.Loss + RelativeLossSupport;
        var first = Array.FindIndex(points, point => point.Loss <= lossLimit);
        var last = Array.FindLastIndex(points, point => point.Loss <= lossLimit);
        if (first == 0 || last == GridIntervals)
        {
            return Fallback(AbsorptionDiagnostic.SearchBoundReached);
        }

        if (points.Skip(first).Take(last - first + 1).Any(point => point.Loss > lossLimit))
        {
            return Fallback(AbsorptionDiagnostic.MultipleSupportedRegions);
        }

        if (points[last].LogRate - points[first].LogRate >= _maximumSupportedLogWidth)
        {
            return Fallback(AbsorptionDiagnostic.BroadSupport);
        }

        var step = 2 * absorptionLimit / GridIntervals;
        var logAbsorption = Refine(best.LogRate - step, best.LogRate + step, logRate => Profile(logRate).Loss);
        var refined = Profile(logAbsorption);
        return IsBounded(refined.Amplitude)
            ? Fallback(AbsorptionDiagnostic.AmplitudeAtBound)
            : MakeFit(CalibrationStatus.AmplitudeAndAbsorptionFitted, refined.Amplitude, logAbsorption, AbsorptionDiagnostic.Identified);

        CalibrationFit Fallback(AbsorptionDiagnostic evidence) =>
            MakeFit(CalibrationStatus.AbsorptionNotIdentifiable, amplitudeOnly.Amplitude, 0, evidence);

        bool IsBounded(double logAmplitude) => Math.Abs(logAmplitude) >= amplitudeLimit - BoundTolerance;

        CalibrationFit MakeFit(CalibrationStatus status, double logAmplitude, double logAbsorption,
            AbsorptionDiagnostic evidence) =>
            new(status, Math.Exp(logAmplitude), Math.Exp(logAbsorption), IsBounded(logAmplitude), clusters, evidence);

        (double Amplitude, double Loss) Profile(double logRate)
        {
            var scale = Math.Exp(logRate);
            var ratios = new double[samples.Length];
            for (var i = 0; i < ratios.Length; i++)
            {
                var predicted = history.At(samples[i].CollectedAt!.Value, scale);
                ratios[i] = observed[i] - Math.Log(Math.Max(predicted, MinimumPredictedForLog));
            }

            double Loss(double logAmplitude)
            {
                var sum = 0d;
                for (var i = 0; i < ratios.Length; i++)
                {
                    var z = (ratios[i] - logAmplitude) / options.LogResidualScale;
                    sum += weights[i] * (StudentDegreesOfFreedom + 1) * double.LogP1(z * z / StudentDegreesOfFreedom);
                }
                return sum;
            }

            double AmplitudePoint(int index) => (2d * index / amplitudeIntervals - 1) * amplitudeLimit;

            var losses = new double[amplitudeIntervals + 1];
            for (var i = 0; i < losses.Length; i++)
            {
                losses[i] = Loss(AmplitudePoint(i));
            }

            var best = (Amplitude: -amplitudeLimit, Loss: losses[0]);
            for (var i = 0; i < losses.Length; i++)
            {
                var left = Math.Max(0, i - 1);
                var right = Math.Min(amplitudeIntervals, i + 1);
                if (losses[i] > losses[left] || losses[i] > losses[right])
                {
                    continue;
                }

                if (losses[i] < best.Loss)
                {
                    best = (AmplitudePoint(i), losses[i]);
                }

                // Student-t loss can have several minima, especially with a narrow residual scale.
                var candidate = Refine(AmplitudePoint(left), AmplitudePoint(right), Loss);
                var candidateLoss = Loss(candidate);
                if (candidateLoss < best.Loss)
                {
                    best = (candidate, candidateLoss);
                }
            }

            return best;
        }
    }

    internal static (double[] Weights, int Clusters) ClusterWeights(LabDiagnostic[] samples, TimeSpan width)
    {
        var weights = new double[samples.Length];
        var clusters = 0;
        for (var start = 0; start < samples.Length;)
        {
            var end = start + 1;
            while (end < samples.Length && samples[end].CollectedAt - samples[start].CollectedAt < width)
            {
                end++;
            }

            Array.Fill(weights, 1d / (end - start), start, end - start);
            clusters++;
            start = end;
        }

        return (weights, clusters);
    }

    private static double GridPoint(int index, double limit) => (2d * index / GridIntervals - 1) * limit;

    private static double Refine(double left, double right, Func<double, double> loss)
    {
        for (var i = 0; i < 36; i++)
        {
            var a = (2 * left + right) / 3;
            var b = (left + 2 * right) / 3;
            if (loss(a) < loss(b))
            {
                right = b;
            }
            else
            {
                left = a;
            }
        }

        return (left + right) / 2;
    }
}
