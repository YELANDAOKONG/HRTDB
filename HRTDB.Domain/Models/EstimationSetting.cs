namespace HRTDB.Domain.Models;

public sealed record EstimationSetting
{
    public string Name { get; init; } = string.Empty;
    public decimal? DecimalValue { get; init; }
    public bool? BooleanValue { get; init; }
    public string? TextValue { get; init; }
    public string? Unit { get; init; }

    public bool IsValid() => !string.IsNullOrWhiteSpace(Name) && Name == Name.Trim() &&
        (Unit is null || !string.IsNullOrWhiteSpace(Unit)) &&
        (DecimalValue.HasValue ? 1 : 0) + (BooleanValue.HasValue ? 1 : 0) + (TextValue is null ? 0 : 1) == 1;

    public static bool Valid(IReadOnlyCollection<EstimationSetting> settings) =>
        settings.All(s => s is not null && s.IsValid()) && settings.DistinctBy(s => s.Name).Count() == settings.Count;
}
