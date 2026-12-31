using System.Collections.Immutable;

using HRTDB.Domain.Models;
using HRTDB.Estimation.Calibration;
using HRTDB.Estimation.Parameters;

namespace HRTDB.Estimation.Core;

/// <param name="AsOf">Only events and result versions available by this instant are used.</param>
/// <param name="LabMarkerId">Identity of the total-hormone marker; required for calibration.</param>
/// <param name="Baseline">Explicit endogenous concentration assumption (E2 in pg/mL, T in ng/dL); required for calibration.</param>
public sealed record EstimationRequest(Guid ProfileId, EstimationTarget Target, DateTimeOffset AsOf,
    double BodyWeightKg, EstimationModel Model, CalibrationMethod Calibration = CalibrationMethod.None,
    Guid? LabMarkerId = null, double? Baseline = null)
{
    public ImmutableArray<BodyMeasurementRecord> WeightHistory { get; init; } = [];
    public double? ShbgNmolPerL { get; init; }
    public double? AlbuminGPerDl { get; init; }
    public string ParameterSetId { get; init; } = ParameterCatalog.DefaultId;
    public ImmutableArray<RouteAdjustment> RouteAdjustments { get; init; } = [];
    public CpaInteractionOptions CpaInteraction { get; init; } = new();
    public CalibrationOptions CalibrationOptions { get; init; } = new();

    /// <summary>Limit delivery to AsOf for patches without a known removal or planned duration. The default projects ongoing wear.</summary>
    public bool LimitOpenPatchWearToCutoff { get; init; }
}
