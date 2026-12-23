namespace HRTDB.Domain.Models;

/// <summary>Values at fit time in the same unit. Preserved when the source report is edited.</summary>
public sealed class PkObservation : TrackedRecord
{
    public Guid ModelId { get; set; }
    public Guid LabItemId { get; set; }
    public DateTimeOffset CollectedAt
    {
        get;
        set => field = value.ToUniversalTime();
    }
    public decimal Observed { get; set; }
    public decimal Predicted { get; set; }
    public string Unit { get; set; } = string.Empty;
    public decimal Residual => Observed - Predicted;
}
