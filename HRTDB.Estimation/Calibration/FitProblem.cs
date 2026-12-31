using HRTDB.Domain.Enums;
using HRTDB.Estimation.Core;
using HRTDB.Estimation.Diagnostics;
using HRTDB.Estimation.Modeling;

namespace HRTDB.Estimation.Calibration;

// One block per route, or one block over the sum. All coordinates are log multipliers.
internal sealed class FitProblem
{
    internal EstimationRequest Request { get; }
    internal CalibrationOptions Options => Request.CalibrationOptions;
    internal LabDiagnostic[] Samples { get; }
    internal double[] Weights { get; }
    internal double[] Limits { get; }
    internal int[] Active { get; }
    internal RouteOfAdministration?[] Routes { get; }
    internal int Clusters { get; }
    internal CancellationToken Cancellation { get; }
    internal DateTimeOffset Anchor => Samples[^1].CollectedAt!.Value;
    private readonly DoseHistory _history;
    private readonly RouteOfAdministration?[] _isolated;
    private readonly double[] _observed;

    internal FitProblem(EstimationRequest request, DoseHistory history, LabDiagnostic[] samples,
        FitParameters parameters, CancellationToken cancellation)
    {
        Request = request;
        Cancellation = cancellation;
        _history = history;
        Routes = Options.Routes == RouteStrategy.Shared ? [null] : [.. history.Routes.Cast<RouteOfAdministration?>()];
        Samples = samples;
        _isolated = [.. samples.Select(Dominant)];
        _observed = [.. Samples.Select(sample => Math.Log(sample.Observed!.Value - request.Baseline!.Value))];
        (Weights, Clusters) = CalibrationSolver.ClusterWeights(Samples, Options.SampleClusterWidth);
        var amplitude = parameters is FitParameters.Amplitude or FitParameters.AmplitudeAbsorption
            or FitParameters.AmplitudeClearance or FitParameters.All;
        var absorption = parameters is FitParameters.Absorption or FitParameters.AmplitudeAbsorption
            or FitParameters.ClearanceAbsorption or FitParameters.All;
        var clearance = parameters is FitParameters.Clearance or FitParameters.AmplitudeClearance
            or FitParameters.ClearanceAbsorption or FitParameters.All;
        Limits = new double[3 * Routes.Length + 1];
        for (var i = 0; i < Routes.Length; i++)
        {
            var route = Routes[i];
            if (!Enumerable.Range(0, Samples.Length).Any(j => (_isolated[j] is null || _isolated[j] == route) &&
                history.Contribution(Time(j), route, 1, 1) >= Options.MinimumContributionFor(request.Target) *
                    (Options.Routes == RouteStrategy.Isolated ? Options.IsolationFraction : 1)))
            {
                continue;
            }
            Limits[3 * i] = amplitude ? Math.Log(Options.MaximumAmplitudeFold) : 0;
            Limits[3 * i + 1] = absorption && (route is null || Parameters.ParameterCatalog.IsDepot(route.Value))
                ? Math.Log(Options.MaximumAbsorptionFold) : 0;
            Limits[3 * i + 2] = clearance ? Math.Log(Options.MaximumClearanceFold) : 0;
        }
        if (request.Calibration == CalibrationMethod.FullBayes && amplitude && Clusters > 1 && Limits.Any(limit => limit > 0))
        {
            Limits[^1] = 4 * Options.FullBayes.DriftSdPerYear;
        }
        Active = [.. Enumerable.Range(0, Limits.Length).Where(i => Limits[i] > 0)];
    }

    private RouteOfAdministration? Dominant(LabDiagnostic sample)
    {
        if (Options.Routes != RouteStrategy.Isolated)
        {
            return null;
        }
        var at = sample.CollectedAt!.Value;
        return Routes.MaxBy(route => _history.Contribution(at, route, 1, 1));
    }

    internal DateTimeOffset Time(int i) => Samples[i].CollectedAt!.Value;
    internal double Prior(int i) => i == Limits.Length - 1 ? Options.FullBayes.DriftSdPerYear : Options.PriorLogSd;
    internal double Clamp(int i, double value) => Math.Clamp(value, -Limits[i], Limits[i]);

    internal double Amplitude(double[] state, int index, DateTimeOffset at)
    {
        var elapsed = (at - Anchor).TotalDays;
        var decay = Request.Calibration == CalibrationMethod.OuKalman ?
            Math.Exp(-Math.Max(0, elapsed) / Options.OuKalman.MemoryDays) : 1;
        return Math.Exp(Clamp(index, state[index] * decay + state[^1] * elapsed / 365.25));
    }

    internal double Predict(double[] state, DateTimeOffset at, RouteOfAdministration? isolated = null)
    {
        var sum = 0d;
        for (var i = 0; i < Routes.Length; i++)
        {
            var route = Routes[i];
            var offset = 3 * i;
            sum += isolated.HasValue && isolated != route ? _history.Contribution(at, route, 1, 1) :
                Amplitude(state, offset, at) * _history.Contribution(at, route,
                    Math.Exp(state[offset + 1]), Math.Exp(state[offset + 2]));
        }
        return sum;
    }

    internal double Residual(double[] state, int i) =>
        _observed[i] - Math.Log(Math.Max(1e-100, Predict(state, Time(i), _isolated[i])));

    // Screen the local log-response Jacobian before priors can mask a redundant direction.
    internal bool HasIndependentEffects()
    {
        const double step = 1e-5;
        const double tolerance = 1e-6;
        var basis = new List<double[]>();
        var state = new double[Limits.Length];
        foreach (var coordinate in Active)
        {
            Cancellation.ThrowIfCancellationRequested();
            var delta = Math.Min(step, Limits[coordinate]);
            var column = new double[Samples.Length];
            for (var j = 0; j < Samples.Length; j++)
            {
                state[coordinate] = delta;
                var plus = Residual(state, j);
                state[coordinate] = -delta;
                column[j] = Math.Sqrt(Weights[j]) * (plus - Residual(state, j)) / (2 * delta);
            }
            state[coordinate] = 0;
            var initial = Norm(column);
            foreach (var vector in basis)
            {
                var projection = column.Zip(vector, (a, b) => a * b).Sum();
                for (var j = 0; j < column.Length; j++)
                {
                    column[j] -= projection * vector[j];
                }
            }
            var length = Norm(column);
            if (!double.IsFinite(length) || length <= tolerance * Math.Max(1, initial))
            {
                return false;
            }
            basis.Add(column.Select(value => value / length).ToArray());
        }
        return true;

        static double Norm(double[] values) => Math.Sqrt(values.Sum(value => value * value));
    }

    internal double Loss(double[] state, bool includePrior = true)
    {
        Cancellation.ThrowIfCancellationRequested();
        var loss = includePrior ? Active.Sum(i => .5 * Math.Pow(state[i] / Prior(i), 2)) : 0;
        for (var i = 0; i < Samples.Length; i++)
        {
            var z = Residual(state, i) / Options.LogResidualScale;
            loss += Weights[i] * 2.5 * Math.Log(1 + z * z / 4);
        }
        return loss;
    }
}
