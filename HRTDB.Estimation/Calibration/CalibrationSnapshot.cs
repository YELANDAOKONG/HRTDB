using HRTDB.Estimation.Modeling;

namespace HRTDB.Estimation.Calibration;

internal sealed record CalibrationSnapshot(DateTimeOffset From, CalibrationFit Fit,
    CalibrationSummary Summary, FitProblem? Problem = null, double[]? State = null, double[]? Center = null)
{
    internal double AmplitudeAt(DateTimeOffset at)
    {
        if (Problem is null || State is null)
        {
            return Fit.Amplitude;
        }
        return Problem.Amplitude(StateAt(at), 0, at);
    }

    internal double Predict(DoseHistory history, DateTimeOffset at)
    {
        if (Problem is null || State is null)
        {
            return Fit.Amplitude * history.At(at, Fit.DepotAbsorption);
        }
        return Problem.Predict(StateAt(at), at);
    }

    private double[] StateAt(DateTimeOffset at)
    {
        if (Center is null || at <= Problem!.Anchor)
        {
            return State!;
        }
        var decay = Math.Exp(-(at - Problem.Anchor).TotalDays / Problem.Options.HybridMipd.MemoryDays);
        return State!.Select((x, i) => Center[i] + decay * (x - Center[i])).ToArray();
    }
}
