namespace HRTDB.Estimation.Diagnostics;

/// <summary>Observed value, fitted total and observed-minus-fitted residual use the run's output unit.</summary>
public sealed record LabDiagnostic(Guid ItemId, DateTimeOffset? CollectedAt, LabDisposition Disposition,
    double? Observed = null, double? Predicted = null, double? Residual = null)
{
    public DateTimeOffset? AvailableAt { get; init; }
}
