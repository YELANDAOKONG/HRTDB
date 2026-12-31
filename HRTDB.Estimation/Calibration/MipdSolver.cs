namespace HRTDB.Estimation.Calibration;

// Bounded MAP search with Student-t measurement errors and independent Gaussian log priors.
internal static class MipdSolver
{
    internal static FitState Fit(FitProblem problem, bool hybrid)
    {
        var state = new double[problem.Limits.Length];
        var steps = problem.Limits.ToArray();
        var best = problem.Loss(state);
        var iterations = hybrid ? problem.Options.HybridMipd.Iterations : problem.Options.Mipd.Iterations;
        for (var pass = 0; pass < iterations; pass++)
        {
            foreach (var i in problem.Active)
            {
                var current = state[i];
                var selected = current;
                foreach (var sign in new[] { -1, 1 })
                {
                    state[i] = problem.Clamp(i, current + sign * steps[i]);
                    var loss = problem.Loss(state);
                    if (loss < best)
                    {
                        best = loss;
                        selected = state[i];
                    }
                }
                state[i] = selected;
                if (current == selected)
                {
                    steps[i] *= .5;
                }
            }
        }
        return FitState.Create(problem, state);
    }
}
