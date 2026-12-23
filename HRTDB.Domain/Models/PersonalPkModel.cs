using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

/// <summary>A versioned set of personal model parameters and its optional fit results.</summary>
public sealed class PersonalPkModel : TrackedRecord
{
    public Guid ProfileId { get; init; }
    public string ModelName { get; set; } = string.Empty;
    public string ModelVersion { get; set; } = string.Empty;
    public int Revision { get; set; } = 1;
    public Guid MedicationId { get; set; }
    public RouteOfAdministration Route { get; set; }
    public Guid MarkerId { get; set; }
    public string? FitMethod { get; set; }
    public DateTimeOffset? FittedAt
    {
        get;
        set => field = value?.ToUniversalTime();
    }
    public string? Notes { get; set; }
    public List<PkParameter> Parameters { get; set; } = [];
    public List<PkObservation> Observations { get; set; } = [];
}

public sealed class PkParameter : TrackedRecord
{
    public Guid ModelId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Value { get; set; }
    public string Unit { get; set; } = string.Empty;
}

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
