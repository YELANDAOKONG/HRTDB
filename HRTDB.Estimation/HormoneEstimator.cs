using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;

namespace HRTDB.Estimation;

// Source: Kira src/pk/index.ts (model choice independent of calibration and evaluation times).
public static class HormoneEstimator
{
    /// <summary>Estimate exogenous hormone from a single profile's snapshots. No state is written back.</summary>
    public static EstimationResult Run(EstimationRequest request, IEnumerable<MedicationLog> medicationLogs,
        IEnumerable<LabReport>? labReports = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(medicationLogs);
        if (request.ProfileId == Guid.Empty || request.AsOf == default ||
            !Enum.IsDefined(request.Hormone) || !Enum.IsDefined(request.Model) || !Enum.IsDefined(request.Calibration) ||
            !double.IsFinite(request.BodyWeightKg) || request.BodyWeightKg < 1 ||
            (request.Baseline is { } baseline && (!double.IsFinite(baseline) || baseline < 0)))
        {
            throw new ArgumentException("Provide a valid profile, cutoff, model, calibration, weight and optional baseline.", nameof(request));
        }

        if (request.Calibration != CalibrationMethod.None &&
            (request.LabMarkerId is null || request.LabMarkerId == Guid.Empty || request.Baseline is null))
        {
            throw new ArgumentException("Calibration requires a total hormone marker and an explicit baseline.", nameof(request));
        }

        request = request with { AsOf = request.AsOf.ToUniversalTime() };
        var history = new DoseHistory(request, medicationLogs);
        var unit = request.Hormone == Hormone.Estradiol ? LabUnit.PgPerMl : LabUnit.NgPerDl;
        var labs = LabEvidence.Collect(request, history, labReports ?? [], unit);
        var fit = Calibration.Fit(request.Calibration, request.Baseline.GetValueOrDefault(), history, labs);
        var results = labs.ToBuilder();
        for (var i = 0; i < results.Count; i++)
        {
            var lab = results[i];
            if (lab.Disposition == LabDisposition.Used)
            {
                var predicted = request.Baseline + fit.Amplitude * history.At(lab.CollectedAt!.Value, fit.DepotAbsorption);
                results[i] = lab with { Predicted = predicted, Residual = lab.Observed - predicted };
            }
        }

        return new(request, unit, history, fit, results.ToImmutable());
    }
}
