using HRTDB.Estimation.Core;
using HRTDB.Estimation.Diagnostics;
using HRTDB.Estimation.Modeling;

namespace HRTDB.Estimation.Calibration;

internal sealed class CalibrationTimeline
{
    private readonly List<CalibrationSnapshot> _steps = [];
    internal CalibrationSnapshot Last => _steps[^1];
    internal CalibrationSnapshot At(DateTimeOffset at) => _steps.Last(step => step.From <= at);

    internal CalibrationTimeline(EstimationRequest request, DoseHistory history, LabDiagnostic[] labs, CancellationToken token)
    {
        if (request.Calibration == CalibrationMethod.Profile)
        {
            var profile = request.CalibrationOptions.Parameters switch
            {
                FitParameters.Amplitude => CalibrationMethod.Amplitude,
                FitParameters.AmplitudeAbsorption => CalibrationMethod.AmplitudeAndAbsorption,
                _ => throw new ArgumentException("Profile supports amplitude and optional depot absorption."),
            };
            request = request with { Calibration = profile, CalibrationOptions = request.CalibrationOptions with
                { Parameters = FitParameters.Amplitude } };
        }
        var options = request.CalibrationOptions;
        var method = request.Calibration;
        var mcmc = options.Mcmc;
        if ((method == CalibrationMethod.OuKalman && options.Parameters != FitParameters.Amplitude) ||
            (method == CalibrationMethod.HybridMipd && options.Parameters is FitParameters.Absorption
                or FitParameters.Clearance or FitParameters.ClearanceAbsorption) ||
            (method is CalibrationMethod.None or CalibrationMethod.Amplitude or CalibrationMethod.AmplitudeAndAbsorption &&
                (options.Routes != RouteStrategy.Shared || options.Parameters != FitParameters.Amplitude)))
        {
            throw new ArgumentException("Unsupported combination of calibration method, routes and parameters.");
        }
        var used = labs.Where(lab => lab.Disposition == LabDisposition.Used).ToArray();
        var forward = options.History == CalibrationHistory.Forward;
        var dates = used.Select(lab => lab.AvailableAt!.Value).Distinct().Order().ToArray();
        var runs = forward ? dates.Length : 1;
        if (method == CalibrationMethod.Mcmc && 2L * runs * (1 + mcmc.Warmup + mcmc.Draws) > mcmc.MaxEvaluations)
        {
            throw new ArgumentException("The requested chains exceed the total MCMC evaluation budget.");
        }
        if (forward && used.Length > 0)
        {
            _steps.Add(new(DateTimeOffset.MinValue, new(CalibrationStatus.NoInformativeSamples), new([])));
            foreach (var date in dates)
            {
                _steps.Add(Fit(date, used.Where(lab => lab.AvailableAt <= date).ToArray()));
            }
        }
        else
        {
            _steps.Add(Fit(DateTimeOffset.MinValue, used));
        }

        CalibrationSnapshot Fit(DateTimeOffset from, LabDiagnostic[] samples)
        {
            token.ThrowIfCancellationRequested();
            if (method is CalibrationMethod.None or CalibrationMethod.Amplitude or CalibrationMethod.AmplitudeAndAbsorption)
            {
                var fit = CalibrationSolver.Fit(request, history, samples);
                if (fit.Status is CalibrationStatus.AbsorptionNotIdentifiable or CalibrationStatus.NoInformativeSamples)
                {
                    if (options.Fallback == FitFallback.Reject)
                    {
                        throw new InvalidOperationException("Insufficient calibration evidence.");
                    }
                    if (options.Fallback == FitFallback.Population)
                    {
                        fit = fit with { Amplitude = 1, DepotAbsorption = 1 };
                    }
                    return new(from, fit, new([], fit.Status.ToString()));
                }
                return new(from, fit, new([]));
            }
            return Personalize(request, history, samples, from, token);
        }
    }

    private static CalibrationSnapshot Personalize(EstimationRequest request, DoseHistory history,
        LabDiagnostic[] samples, DateTimeOffset from, CancellationToken token)
    {
        var options = request.CalibrationOptions;
        var problem = new FitProblem(request, history, samples, options.Parameters, token);
        var reason = Evidence(problem, history);
        if (reason is not null)
        {
            if (options.Fallback == FitFallback.Reject)
            {
                throw new InvalidOperationException(reason);
            }
            if (options.Fallback == FitFallback.Population || problem.Samples.Length == 0)
            {
                return Population(reason);
            }
            problem = new FitProblem(request, history, samples, FitParameters.Amplitude, token);
            if (problem.Active.Length == 0 || problem.Clusters < problem.Active.Length ||
                !problem.HasIndependentEffects())
            {
                return Population(reason);
            }
        }
        var center = request.Calibration == CalibrationMethod.HybridMipd ? MipdSolver.Fit(problem, true).Mean : null;
        var state = request.Calibration switch
        {
            CalibrationMethod.Mipd => MipdSolver.Fit(problem, false),
            CalibrationMethod.HybridMipd => KalmanSolver.Fit(problem, center),
            CalibrationMethod.Ekf or CalibrationMethod.OuKalman => KalmanSolver.Fit(problem),
            CalibrationMethod.FullBayes => PosteriorSolver.Integrate(problem),
            CalibrationMethod.Mcmc => PosteriorSolver.Sample(problem),
            _ => throw new ArgumentOutOfRangeException(nameof(request)),
        };
        var summary = state.Summary with { FallbackReason = reason };
        if (summary.Converged == false)
        {
            if (options.Fallback == FitFallback.Reject)
            {
                throw new InvalidOperationException("Posterior diagnostics failed.");
            }
            var fallback = Population("Posterior diagnostics failed.");
            if (options.Fallback == FitFallback.Amplitude)
            {
                var simpler = request with { Calibration = CalibrationMethod.Mipd,
                    CalibrationOptions = options with { Parameters = FitParameters.Amplitude, Fallback = FitFallback.Population } };
                fallback = Personalize(simpler, history, samples, from, token);
            }
            return fallback with { Fit = fallback.Fit with { Status = CalibrationStatus.Degraded },
                Summary = summary with { FallbackReason = "Posterior diagnostics failed.",
                    Estimates = fallback.Summary.Estimates, DriftPerYear = null } };
        }
        var shared = options.Routes == RouteStrategy.Shared;
        var result = new CalibrationFit(reason is null ? CalibrationStatus.Personalized : CalibrationStatus.Degraded,
            shared ? Math.Exp(state.Mean[0]) : 1, shared ? Math.Exp(state.Mean[1]) : 1,
            problem.Active.Any(i => i % 3 == 0 && i < state.Mean.Length - 1 &&
                Math.Abs(state.Mean[i]) >= problem.Limits[i] - 1e-6), problem.Clusters);
        return new(from, result, summary, problem, state.Mean, center);

        CalibrationSnapshot Population(string message) => new(from,
            new(problem.Samples.Length == 0 ? CalibrationStatus.NoInformativeSamples : CalibrationStatus.Degraded,
                IndependentSampleClusters: problem.Clusters), new([], message));
    }

    private static string? Evidence(FitProblem problem, DoseHistory history)
    {
        if (problem.Samples.Length == 0 || problem.Active.Length == 0)
        {
            return "No informative samples for the selected routes.";
        }
        var parameters = problem.Options.Parameters;
        var absorption = parameters is FitParameters.Absorption or FitParameters.AmplitudeAbsorption
            or FitParameters.ClearanceAbsorption or FitParameters.All;
        if (absorption && !problem.Samples.Any(lab => history.HasDepotContributionAt(lab.CollectedAt!.Value)))
        {
            return "No depot contribution.";
        }
        var minimum = parameters == FitParameters.Amplitude ? 1 : problem.Options.MinimumClusters;
        if (absorption)
        {
            minimum = Math.Max(minimum, problem.Options.MinimumAbsorptionClusters);
        }
        if (problem.Clusters < Math.Max(minimum, problem.Active.Length))
        {
            return "Too few independent samples.";
        }
        return problem.HasIndependentEffects() ? null : "Samples cannot distinguish the selected parameter effects.";
    }
}
