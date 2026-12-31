namespace HRTDB.Estimation.Calibration;

// Scalar log-observation EKF. The OU variant reverts to the population or MAP center.
internal static class KalmanSolver
{
    internal static FitState Fit(FitProblem problem, double[]? center = null)
    {
        var options = problem.Options;
        var ou = problem.Request.Calibration != CalibrationMethod.Ekf;
        var memory = center is null ? options.OuKalman.MemoryDays : options.HybridMipd.MemoryDays;
        var state = center?.ToArray() ?? new double[problem.Limits.Length];
        var indices = center is null ? problem.Active : problem.Active.Where(i => i % 3 == 0).ToArray();
        var variance = options.PriorLogSd * options.PriorLogSd;
        var covariance = new double[state.Length, state.Length];
        foreach (var i in indices)
        {
            covariance[i, i] = variance;
        }
        for (var sample = 0; sample < problem.Samples.Length; sample++)
        {
            problem.Cancellation.ThrowIfCancellationRequested();
            var days = sample == 0 ? 0 : (problem.Time(sample) - problem.Time(sample - 1)).TotalDays;
            var decay = ou ? Math.Exp(-days / memory) : 1;
            var noise = ou ? variance * (1 - decay * decay) : Math.Pow(options.Ekf.ProcessSdPerDay, 2) * days;
            foreach (var i in indices)
            {
                state[i] = decay * state[i] + (1 - decay) * (center?[i] ?? 0);
                foreach (var j in indices)
                {
                    covariance[i, j] *= decay * decay;
                }
                covariance[i, i] += noise;
            }
            var innovation = problem.Residual(state, sample);
            var gradient = new double[state.Length];
            foreach (var i in indices)
            {
                const double delta = 1e-5;
                var original = state[i];
                var step = original > 0 ? -delta : delta;
                state[i] += step;
                gradient[i] = (innovation - problem.Residual(state, sample)) / step;
                state[i] = original;
            }
            var cross = new double[state.Length];
            foreach (var i in indices)
            {
                cross[i] = indices.Sum(j => covariance[i, j] * gradient[j]);
            }
            var scale = Math.Pow(options.LogResidualScale, 2) / problem.Weights[sample] +
                indices.Sum(i => gradient[i] * cross[i]);
            foreach (var i in indices)
            {
                state[i] = problem.Clamp(i, state[i] + innovation * cross[i] / scale);
                foreach (var j in indices)
                {
                    covariance[i, j] -= cross[i] * cross[j] / scale;
                }
            }
        }
        return FitState.Create(problem, state);
    }
}
