using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

public sealed class PkRouteAdjustment : TrackedRecord
{
    public Guid ModelId { get; set; }
    public string CompoundCode { get; set; } = string.Empty;
    public RouteOfAdministration Route { get; set; }
    public Guid? MedicationId { get; set; }
    public string Source { get; set; } = string.Empty;
    public List<EstimationSetting> Settings { get; set; } = [];

    public static string NormalizeCode(string code) => code.Trim().ToUpperInvariant() switch
    {
        "BICAL" => "BICA",
        "EEN" => "EN",
        var normalized => normalized,
    };

    public bool HasValidSettings() =>
        !string.IsNullOrWhiteSpace(CompoundCode) && !string.IsNullOrWhiteSpace(Source) &&
        MedicationId != Guid.Empty && Enum.IsDefined(Route) && EstimationSetting.Valid(Settings);
}
