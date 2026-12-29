namespace HRTDB.Domain.Models;

public sealed class PersonalPkModel : TrackedRecord
{
    public Guid ProfileId { get; set; }
    public string TargetId { get; set; } = string.Empty;
    public string AlgorithmId { get; set; } = string.Empty;
    public string ParameterSetId { get; set; } = string.Empty;
    public Guid SeriesId { get; set; } = Guid.NewGuid();
    public string ModelName { get; set; } = string.Empty;
    public string ModelVersion { get; set; } = string.Empty;
    public int Revision { get; set; } = 1;
    public Guid? MarkerId { get; set; }
    public string? FitMethod { get; set; }
    public DateTimeOffset? FittedAt { get; set => field = value?.ToUniversalTime(); }
    public string? Notes { get; set; }
    public List<PkRouteAdjustment> RouteAdjustments { get; set; } = [];
    public List<PkParameter> Parameters { get; set; } = [];
    public List<PkObservation> Observations { get; set; } = [];

    public bool HasValidDefinition() =>
        SeriesId != Guid.Empty && Revision > 0 && !string.IsNullOrWhiteSpace(TargetId) && !string.IsNullOrWhiteSpace(AlgorithmId) &&
        !string.IsNullOrWhiteSpace(ModelName) && !string.IsNullOrWhiteSpace(ModelVersion) &&
        !string.IsNullOrWhiteSpace(ParameterSetId) && MarkerId != Guid.Empty &&
        (FittedAt.HasValue ? !string.IsNullOrWhiteSpace(FitMethod) : FitMethod is null) &&
        (Observations.Count == 0 || (MarkerId.HasValue && FittedAt.HasValue));
}
