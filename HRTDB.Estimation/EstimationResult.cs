using System.Collections.Immutable;

using HRTDB.Domain.Enums;

namespace HRTDB.Estimation;

public sealed class EstimationResult
{
    private readonly DoseHistory _history;

    internal EstimationResult(EstimationRequest request, LabUnit unit, DoseHistory history, CalibrationFit fit,
        ImmutableArray<LabDiagnostic> labs)
    {
        Request = request;
        Unit = unit;
        _history = history;
        CalibrationStatus = fit.Status;
        Amplitude = fit.Amplitude;
        DepotAbsorption = fit.DepotAbsorption;
        AmplitudeAtBound = fit.AmplitudeAtBound;
        LabDiagnostics = labs;
    }

    public EstimationRequest Request { get; }
    public LabUnit Unit { get; }
    public string ModelVersion => "1.0.0";
    public string ParameterVersion => ParameterCatalog.Version;
    public string CalibrationVersion => "1.0.0";
    public CalibrationStatus CalibrationStatus { get; }
    public double Amplitude { get; }
    public double DepotAbsorption { get; }
    public bool AmplitudeAtBound { get; }
    public ImmutableArray<DoseDiagnostic> DoseDiagnostics => _history.Diagnostics;
    public ImmutableArray<LabDiagnostic> LabDiagnostics { get; }

    /// <summary>Evaluate at an exact instant. After the cutoff only the known administrations are projected.</summary>
    public ConcentrationEstimate At(DateTimeOffset at)
    {
        var incomplete = _history.IsIncompleteAt(at);
        var exogenous = Amplitude * _history.At(at, DepotAbsorption);
        return new(at.ToUniversalTime(), exogenous, incomplete ? null : Request.Baseline + exogenous,
            incomplete, _history.UsesPlannedWearAt(at));
    }
}
