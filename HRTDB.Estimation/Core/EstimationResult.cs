using System.Collections.Immutable;

using HRTDB.Domain.Enums;
using HRTDB.Estimation.Calibration;
using HRTDB.Estimation.Diagnostics;
using HRTDB.Estimation.Modeling;
using HRTDB.Estimation.Parameters;

namespace HRTDB.Estimation.Core;

public sealed class EstimationResult
{
    private readonly DoseHistory _history;

    private readonly CalibrationTimeline _timeline;

    public CalibrationSummary Calibration => _timeline.Last.Summary;
    public ImmutableArray<AppliedDoseParameters> AppliedParametersAt(DateTimeOffset at) =>
        _history.GetAppliedParameters(_timeline.At(at));

    public CalibrationSummary CalibrationAt(DateTimeOffset at) => _timeline.At(at).Summary;

    internal EstimationResult(EstimationRequest request, LabUnit unit, DoseHistory history, CalibrationTimeline timeline,
        ImmutableArray<LabDiagnostic> labs, ParameterSetInfo parameterSet)
    {
        _timeline = timeline;
        var fit = timeline.Last.Fit;
        Request = request;
        Unit = unit;
        _history = history;
        CalibrationStatus = fit.Status;
        Amplitude = fit.Amplitude;
        DepotAbsorption = fit.DepotAbsorption;
        AmplitudeAtBound = fit.AmplitudeAtBound;
        IndependentSampleClusters = fit.IndependentSampleClusters;
        AbsorptionEvidence = fit.AbsorptionEvidence;
        LabDiagnostics = labs;
        ParameterSet = parameterSet;
        AppliedParameters = history.GetAppliedParameters(timeline.Last);
    }

    public EstimationRequest Request { get; }
    public LabUnit Unit { get; }
    public string ModelVersion => "1.7.0";
    public ParameterSetInfo ParameterSet { get; }
    public string CalibrationVersion => "2.0.0";
    public CalibrationStatus CalibrationStatus { get; }
    public double Amplitude { get; }
    public double DepotAbsorption { get; }
    public bool AmplitudeAtBound { get; }
    public int IndependentSampleClusters { get; }
    public AbsorptionDiagnostic AbsorptionEvidence { get; }
    public ImmutableArray<DoseDiagnostic> DoseDiagnostics => _history.Diagnostics;
    public ImmutableArray<AppliedDoseParameters> AppliedParameters { get; }
    public ImmutableArray<LabDiagnostic> LabDiagnostics { get; }

    /// <summary>Vermeulen free T in ng/dL. Requires a complete total T including an explicit baseline.</summary>
    public double? FreeTestosteroneAt(DateTimeOffset at, double? shbgNmolPerL = null, double? albuminGPerDl = null)
    {
        if (Request.Target != EstimationTarget.Testosterone)
        {
            throw new InvalidOperationException("Free testosterone requires a testosterone request.");
        }

        return At(at).Total is { } total ? FreeTestosterone(total,
            shbgNmolPerL ?? Request.ShbgNmolPerL ?? 30, albuminGPerDl ?? Request.AlbuminGPerDl ?? 4.3) : null;
    }

    /// <summary>Vermeulen binding calculation. Total and free testosterone are both in ng/dL.</summary>
    public static double FreeTestosterone(double totalNgPerDl, double shbgNmolPerL = 30, double albuminGPerDl = 4.3)
    {
        if (!double.IsFinite(totalNgPerDl) || totalNgPerDl < 0 || !double.IsFinite(shbgNmolPerL) ||
            shbgNmolPerL < 0 || !double.IsFinite(albuminGPerDl) || albuminGPerDl < 0)
        {
            throw new ArgumentException("Concentrations must be finite and nonnegative.");
        }

        // Oyama features/testosterone.ts, with the positive root rationalized near zero.
        var total = totalNgPerDl / 28.84;
        var a = 1 + 3.6e-5 * (albuminGPerDl * 1e10 / 66500);
        var b = a + shbgNmolPerL - total;
        var root = Math.Sqrt(b * b + 4 * a * total);
        return 28.84 * (b >= 0 ? 2 * total / (root + b) : (root - b) / (2 * a));
    }

    public (ConcentrationEstimate Estradiol, ConcentrationEstimate Cpa) WithCpaAt(EstimationResult cpa, DateTimeOffset at) =>
        WithCpaAt(cpa, at, Request.CpaInteraction);

    /// <summary>Apply optional interactions to a matched pair without changing the source runs or fitting CPA.</summary>
    public (ConcentrationEstimate Estradiol, ConcentrationEstimate Cpa) WithCpaAt(
        EstimationResult cpa, DateTimeOffset at, CpaInteractionOptions options)
    {
        ArgumentNullException.ThrowIfNull(cpa);
        ArgumentNullException.ThrowIfNull(options);
        if (!options.IsValid || Request.Target != EstimationTarget.Estradiol ||
            cpa.Request.Target != EstimationTarget.CyproteroneAcetate || Request.ProfileId != cpa.Request.ProfileId ||
            Request.AsOf != cpa.Request.AsOf || (options.ApplyEstradiolAmplitudeToCpa &&
            Request.CalibrationOptions.Routes != RouteStrategy.Shared))
        {
            throw new ArgumentException("Use matched E2 and CPA runs, valid interaction options and a shared amplitude for transfer.");
        }
        var e2 = At(at);
        var antiandrogen = cpa.At(at);
        if (options.ApplyEstradiolAmplitudeToCpa)
        {
            var step = _timeline.At(at);
            var scale = step.AmplitudeAt(at);
            antiandrogen = antiandrogen with { Exogenous = antiandrogen.Exogenous * scale, Total = antiandrogen.Total * scale };
        }
        if (options.ApplyCpaInhibitionToEstradiol)
        {
            if (antiandrogen.Total is not { } concentration)
            {
                throw new InvalidOperationException("CPA inhibition requires a complete CPA history.");
            }
            var inhibition = concentration == 0 ? 0 : options.MaximumInhibition /
                (1 + Math.Pow(options.HalfMaxNgPerMl / concentration, options.HillExponent));
            var adjusted = e2.Exogenous / (1 - inhibition);
            e2 = e2 with { Exogenous = adjusted, Total = e2.HasIncompleteHistory ? null : adjusted + Request.Baseline };
        }
        return (e2, antiandrogen);
    }

    /// <summary>Evaluate at an exact instant. After the cutoff only the known administrations are projected.</summary>
    public ConcentrationEstimate At(DateTimeOffset at)
    {
        var baseline = Request.Target is EstimationTarget.CyproteroneAcetate or EstimationTarget.Bicalutamide ? 0 : Request.Baseline;
        var incomplete = _history.IsIncompleteAt(at);
        var exogenous = _timeline.At(at).Predict(_history, at);
        return new(at.ToUniversalTime(), exogenous, incomplete ? null : baseline + exogenous,
            incomplete, _history.UsesPlannedWearAt(at));
    }
}
