using HRTDB.Domain.Models;

namespace HRTDB.Estimation.Core;

public sealed record ConcentrationInput(DateTimeOffset AsOf, double BodyWeightKg,
    IEnumerable<MedicationLog> MedicationLogs, IEnumerable<LabReport>? LabReports = null,
    IEnumerable<BodyMeasurementRecord>? WeightHistory = null)
{
    public CancellationToken CancellationToken { get; init; }

    /// <inheritdoc cref="EstimationRequest.LimitOpenPatchWearToCutoff"/>
    public bool LimitOpenPatchWearToCutoff { get; init; }
}
