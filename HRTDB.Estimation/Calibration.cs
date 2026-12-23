namespace HRTDB.Estimation;

// Sources: Transmtf mipd.ts and Featherline PkCalibrationSolver.kt (Student-t log residuals);
// Oyama estimators.ts and HRT-Recorder PKcore.swift (time clusters and minimum evidence).
// The bounded profile search and its diagnostic thresholds are HRTDB engineering choices.
internal static class Calibration
{
    private const int GridIntervals = 48;
    private static readonly double AmplitudeLimit = Math.Log(20);
    private static readonly double AbsorptionLimit = Math.Log(4);

    public static CalibrationFit Fit(CalibrationMethod method, double baseline, DoseHistory history,
        IEnumerable<LabDiagnostic> diagnostics)
    {
        if (method == CalibrationMethod.None)
        {
            return new(CalibrationStatus.NotRequested);
        }

        var samples = diagnostics.Where(sample => sample.Disposition == LabDisposition.Used).ToArray();
        if (samples.Length == 0)
        {
            return new(CalibrationStatus.NoInformativeSamples);
        }

        var observed = samples.Select(sample => Math.Log(sample.Observed!.Value - baseline)).ToArray();
        var weights = ClusterWeights(samples, out var clusters);
        var amplitudeOnly = Profile(0);
        if (method == CalibrationMethod.Amplitude)
        {
            return MakeFit(CalibrationStatus.AmplitudeFitted, amplitudeOnly.Amplitude, 0);
        }

        if (clusters < 3)
        {
            return MakeFit(CalibrationStatus.AbsorptionNotIdentifiable, amplitudeOnly.Amplitude, 0);
        }

        var points = new (double LogRate, double Amplitude, double Loss)[GridIntervals + 1];
        for (var i = 0; i < points.Length; i++)
        {
            var logRate = GridPoint(i, AbsorptionLimit);
            var (amplitude, loss) = Profile(logRate);
            points[i] = (logRate, amplitude, loss);
        }

        var best = points.MinBy(point => point.Loss);
        // This profile support check is a diagnostic, not a clinical confidence interval.
        var first = Array.FindIndex(points, point => point.Loss <= best.Loss + 3.84);
        var last = Array.FindLastIndex(points, point => point.Loss <= best.Loss + 3.84);
        if (first == 0 || last == GridIntervals || points[last].LogRate - points[first].LogRate >= AbsorptionLimit ||
            points.Skip(first).Take(last - first + 1).Any(point => point.Loss > best.Loss + 3.84) || IsBounded(best.Amplitude))
        {
            return MakeFit(CalibrationStatus.AbsorptionNotIdentifiable, amplitudeOnly.Amplitude, 0);
        }

        var step = 2 * AbsorptionLimit / GridIntervals;
        var logAbsorption = Refine(best.LogRate - step, best.LogRate + step, logRate => Profile(logRate).Loss);
        var refined = Profile(logAbsorption);
        return IsBounded(refined.Amplitude)
            ? MakeFit(CalibrationStatus.AbsorptionNotIdentifiable, amplitudeOnly.Amplitude, 0)
            : MakeFit(CalibrationStatus.AmplitudeAndAbsorptionFitted, refined.Amplitude, logAbsorption);

        (double Amplitude, double Loss) Profile(double logRate)
        {
            var scale = Math.Exp(logRate);
            var ratios = new double[samples.Length];
            for (var i = 0; i < ratios.Length; i++)
            {
                var predicted = history.At(samples[i].CollectedAt!.Value, scale);
                ratios[i] = observed[i] - Math.Log(Math.Max(predicted, 1e-100));
            }

            double Loss(double logAmplitude)
            {
                var sum = 0d;
                for (var i = 0; i < ratios.Length; i++)
                {
                    var z = (ratios[i] - logAmplitude) / .30;
                    sum += weights[i] * 5 * double.LogP1(z * z / 4);
                }
                return sum;
            }

            var bestIndex = 0;
            var bestLoss = Loss(-AmplitudeLimit);
            for (var i = 1; i <= GridIntervals; i++)
            {
                var loss = Loss(GridPoint(i, AmplitudeLimit));
                if (loss < bestLoss)
                {
                    bestIndex = i;
                    bestLoss = loss;
                }
            }

            var candidate = Refine(GridPoint(Math.Max(0, bestIndex - 1), AmplitudeLimit),
                GridPoint(Math.Min(GridIntervals, bestIndex + 1), AmplitudeLimit), Loss);
            return Loss(candidate) < bestLoss ? (candidate, Loss(candidate)) : (GridPoint(bestIndex, AmplitudeLimit), bestLoss);
        }
    }

    private static double[] ClusterWeights(LabDiagnostic[] samples, out int clusters)
    {
        var weights = new double[samples.Length];
        clusters = 0;
        for (var start = 0; start < samples.Length;)
        {
            var end = start + 1;
            while (end < samples.Length && samples[end].CollectedAt - samples[start].CollectedAt < TimeSpan.FromHours(6))
            {
                end++;
            }

            Array.Fill(weights, 1d / (end - start), start, end - start);
            clusters++;
            start = end;
        }

        return weights;
    }

    private static double GridPoint(int index, double limit) => (2d * index / GridIntervals - 1) * limit;

    private static double Refine(double left, double right, Func<double, double> loss)
    {
        for (var i = 0; i < 36; i++)
        {
            var a = (2 * left + right) / 3;
            var b = (left + 2 * right) / 3;
            if (loss(a) < loss(b)) right = b;
            else left = a;
        }

        return (left + right) / 2;
    }

    private static bool IsBounded(double logAmplitude) => Math.Abs(logAmplitude) >= AmplitudeLimit - 1e-6;

    private static CalibrationFit MakeFit(CalibrationStatus status, double logAmplitude, double logAbsorption) =>
        new(status, Math.Exp(logAmplitude), Math.Exp(logAbsorption), IsBounded(logAmplitude));
}
