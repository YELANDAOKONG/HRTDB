using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;
using HRTDB.Estimation.Calibration;
using HRTDB.Estimation.Diagnostics;
using HRTDB.Estimation.Modeling;
using HRTDB.Estimation.Parameters;

namespace HRTDB.Estimation.Core;

// Source: Kira src/pk/index.ts (model choice independent of calibration and evaluation times).
public static class HormoneEstimator
{
    public static EstimationEngine<ConcentrationInput, EstimationResult> Engine { get; } =
        new(Enum.GetNames<EstimationModel>().ToDictionary(id => id,
            _ => (EstimationEngine<ConcentrationInput, EstimationResult>.Algorithm)ConcentrationEngine.Estimate));

    /// <summary>Estimate exogenous hormone from a single profile's snapshots. No state is written back.</summary>
    public static EstimationResult Run(EstimationRequest request, IEnumerable<MedicationLog> medicationLogs,
        IEnumerable<LabReport>? labReports = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(medicationLogs);
        if (new[] { request.ShbgNmolPerL, request.AlbuminGPerDl }.Any(value => value.HasValue &&
            (request.Target != EstimationTarget.Testosterone || !double.IsFinite(value.Value) || value.Value < 0)) ||
            request.ProfileId == Guid.Empty || request.AsOf == default ||
            !Enum.IsDefined(request.Target) || !Enum.IsDefined(request.Model) || !Enum.IsDefined(request.Calibration) ||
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

        if (request.CalibrationOptions is null || !request.CalibrationOptions.IsValid())
        {
            throw new ArgumentException("Calibration options contain invalid bounds or evidence limits.", nameof(request));
        }

        if (request.CpaInteraction is not { IsValid: true } interaction ||
            (request.Target != EstimationTarget.Estradiol && interaction != new CpaInteractionOptions()) ||
            (interaction.ApplyEstradiolAmplitudeToCpa && request.CalibrationOptions.Routes != RouteStrategy.Shared))
        {
            throw new ArgumentException("CPA interaction settings require an E2 request and shared amplitude for transfer.");
        }
        var parameterSet = ParameterCatalog.Find(request.ParameterSetId)
            ?? throw new ArgumentException("Provide a registered parameter set ID.", nameof(request));
        if (request.Target is EstimationTarget.CyproteroneAcetate or EstimationTarget.Bicalutamide &&
            (request.Calibration != CalibrationMethod.None || request.LabMarkerId is not null ||
             request.Baseline is not (null or 0) || !parameterSet.Entries.Any(entry => entry.Target == request.Target)))
        {
            throw new ArgumentException("Oral antiandrogens require a supported parameter set, zero baseline and no lab fitting.", nameof(request));
        }

        var adjustments = ValidateAdjustments(request, parameterSet);
        request = request with { AsOf = request.AsOf.ToUniversalTime() };
        var history = new DoseHistory(request, medicationLogs, parameterSet, adjustments);
        var unit = request.Target switch
        {
            EstimationTarget.Estradiol => LabUnit.PgPerMl,
            EstimationTarget.Testosterone => LabUnit.NgPerDl,
            EstimationTarget.CyproteroneAcetate or EstimationTarget.Bicalutamide => LabUnit.NgPerMl,
            _ => throw new ArgumentOutOfRangeException(nameof(request)),
        };
        var labs = LabEvidence.Collect(request, history, labReports ?? [], unit);
        var timeline = new CalibrationTimeline(request, history, [.. labs], cancellationToken);
        var results = labs.ToBuilder();
        for (var i = 0; i < results.Count; i++)
        {
            var lab = results[i];
            if (lab.Disposition == LabDisposition.Used)
            {
                var predicted = request.Baseline + timeline.At(lab.CollectedAt!.Value).Predict(history, lab.CollectedAt.Value);
                results[i] = lab with { Predicted = predicted, Residual = lab.Observed - predicted };
            }
        }

        return new(request, unit, history, timeline, results.ToImmutable(), parameterSet.Info);
    }

    private static Dictionary<(string Compound, RouteOfAdministration Route, Guid? MedicationId), RouteAdjustment> ValidateAdjustments(
        EstimationRequest request, ParameterSet parameterSet)
    {
        if (request.RouteAdjustments.IsDefault)
        {
            throw new ArgumentException("Route adjustments must be an initialized collection.", nameof(request));
        }

        var adjustments = new Dictionary<(string, RouteOfAdministration, Guid?), RouteAdjustment>();
        foreach (var adjustment in request.RouteAdjustments)
        {
            if (adjustment is null || ParameterCatalog.CanonicalCompoundCode(adjustment.CompoundCode) is not { Length: > 0 } compound)
            {
                throw new ArgumentException("Each route adjustment requires a compound code.", nameof(request));
            }

            // Validate against the generic route. A rate-specific patch has no absorption step to scale.
            var parameters = parameterSet.EntriesFor(request.Model).Where(entry => entry.Target == request.Target &&
                entry.CompoundCode == compound && entry.Route == adjustment.Route &&
                entry.PatchReleaseMcgPerDay is null);
            if (!parameters.Any() || parameters.Any(entry => !adjustment.IsValidFor(entry, request.Model)))
            {
                throw new ArgumentException("Route adjustments require valid values and a source for a supported compound and route.", nameof(request));
            }

            if (adjustment.MedicationId == Guid.Empty ||
                !adjustments.TryAdd((compound, adjustment.Route, adjustment.MedicationId), adjustment))
            {
                throw new ArgumentException("Provide at most one adjustment per compound, route and medication scope.", nameof(request));
            }
        }

        return adjustments;
    }
}
