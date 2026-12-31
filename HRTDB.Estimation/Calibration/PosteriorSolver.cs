namespace HRTDB.Estimation.Calibration;

// Prior importance integration for the drift model; two Metropolis chains for personal PK.
internal static class PosteriorSolver
{
    internal static FitState Integrate(FitProblem problem)
    {
        var options = problem.Options.FullBayes;
        var random = new Random(options.Seed);
        var draws = new double[options.Draws][];
        var losses = new double[options.Draws];
        for (var n = 0; n < draws.Length; n++)
        {
            var state = new double[problem.Limits.Length];
            foreach (var i in problem.Active)
            {
                do
                {
                    problem.Cancellation.ThrowIfCancellationRequested();
                    state[i] = Gaussian(random) * problem.Prior(i);
                }
                while (Math.Abs(state[i]) > problem.Limits[i]);
            }
            draws[n] = state;
            losses[n] = problem.Loss(state, includePrior: false);
        }
        var minimum = losses.Min();
        var weights = losses.Select(loss => Math.Exp(minimum - loss)).ToArray();
        var effective = Math.Pow(weights.Sum(), 2) / weights.Sum(w => w * w);
        var fit = Summarize(problem, draws, weights);
        return fit with { Summary = fit.Summary with { EffectiveSamples = effective, Converged = effective >= 20 } };
    }

    internal static FitState Sample(FitProblem problem)
    {
        var options = problem.Options.Mcmc;
        var random = new Random(options.Seed);
        var draws = new double[2 * options.Draws][];
        var accepted = new int[2];
        for (var chain = 0; chain < 2; chain++)
        {
            var state = new double[problem.Limits.Length];
            foreach (var i in problem.Active)
            {
                state[i] = problem.Clamp(i, (chain == 0 ? -1 : 1) * problem.Prior(i));
            }
            var loss = problem.Loss(state);
            for (var n = -options.Warmup; n < options.Draws; n++)
            {
                problem.Cancellation.ThrowIfCancellationRequested();
                var candidate = state.ToArray();
                foreach (var i in problem.Active)
                {
                    candidate[i] += Gaussian(random) * options.ProposalSd;
                }
                if (problem.Active.All(i => Math.Abs(candidate[i]) <= problem.Limits[i]))
                {
                    var next = problem.Loss(candidate);
                    if (Math.Log(random.NextDouble()) < loss - next)
                    {
                        state = candidate;
                        loss = next;
                        if (n >= 0)
                        {
                            accepted[chain]++;
                        }
                    }
                }
                if (n >= 0)
                {
                    draws[chain * options.Draws + n] = state;
                }
            }
        }
        var rHat = problem.Active.Max(i => RHat(draws, i));
        var fit = Summarize(problem, draws, Enumerable.Repeat(1d, draws.Length).ToArray());
        return fit with { Summary = fit.Summary with { AcceptanceRate = (double)accepted.Sum() / draws.Length,
            MaximumRHat = double.IsFinite(rHat) ? rHat : null, Converged = rHat <= 1.1 && accepted.All(count => count > 0) } };
    }

    private static double RHat(double[][] draws, int index)
    {
        var n = draws.Length / 2;
        var a = draws.Take(n).Select(x => x[index]).ToArray();
        var b = draws.Skip(n).Select(x => x[index]).ToArray();
        var first = a.Average();
        var second = b.Average();
        var within = (a.Sum(x => Math.Pow(x - first, 2)) + b.Sum(x => Math.Pow(x - second, 2))) / (2 * (n - 1));
        return within == 0 ? double.PositiveInfinity :
            Math.Sqrt(1 - 1d / n + Math.Pow(first - second, 2) / (2 * within));
    }

    private static double Gaussian(Random random) =>
        Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(Math.Tau * random.NextDouble());

    private static FitState Summarize(FitProblem problem, double[][] draws, double[] weights)
    {
        var total = weights.Sum();
        var mean = new double[problem.Limits.Length];
        var lower = new double[mean.Length];
        var upper = new double[mean.Length];
        var tail = (1 - problem.Options.CredibleMass) / 2;
        foreach (var i in problem.Active)
        {
            problem.Cancellation.ThrowIfCancellationRequested();
            var sorted = Enumerable.Range(0, draws.Length).OrderBy(n => draws[n][i]).ToArray();
            mean[i] = sorted.Sum(n => draws[n][i] * weights[n]) / total;
            lower[i] = Quantile(tail);
            upper[i] = Quantile(1 - tail);

            double Quantile(double probability)
            {
                var cumulative = 0d;
                foreach (var n in sorted)
                {
                    cumulative += weights[n];
                    if (cumulative >= probability * total)
                    {
                        return draws[n][i];
                    }
                }
                return draws[sorted[^1]][i];
            }
        }
        return FitState.Create(problem, mean, lower, upper);
    }
}
