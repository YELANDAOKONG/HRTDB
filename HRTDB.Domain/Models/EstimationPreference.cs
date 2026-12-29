namespace HRTDB.Domain.Models;

public sealed class EstimationPreference : TrackedRecord
{
    public Guid ProfileId { get; set; }
    public string TargetId { get; set; } = string.Empty;
    public string AlgorithmId { get; set; } = string.Empty;
    public string ParameterSetId { get; set; } = string.Empty;
    public Guid? PersonalPkModelId { get; set; }
    public Guid? MarkerId { get; set; }
    public string CalibrationMethodId { get; set; } = string.Empty;
    public List<EstimationSetting> Settings { get; set; } = [];

    public bool HasValidSettings() =>
        !string.IsNullOrWhiteSpace(TargetId) && !string.IsNullOrWhiteSpace(AlgorithmId) &&
        !string.IsNullOrWhiteSpace(ParameterSetId) && !string.IsNullOrWhiteSpace(CalibrationMethodId) &&
        MarkerId != Guid.Empty && PersonalPkModelId != Guid.Empty && EstimationSetting.Valid(Settings);

    public bool Matches(PersonalPkModel? model) => model is null ? PersonalPkModelId is null :
        PersonalPkModelId == model.Id && ProfileId == model.ProfileId && TargetId == model.TargetId &&
        AlgorithmId == model.AlgorithmId && ParameterSetId == model.ParameterSetId &&
        (ArchivedAt.HasValue || !model.ArchivedAt.HasValue);
}
