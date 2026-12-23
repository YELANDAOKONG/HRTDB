namespace HRTDB.Domain.Models;

/// <summary>
/// Defines a laboratory marker (test / analyte) that can appear in a
/// <see cref="LabReport"/>. Built-in markers cover common HRT-related tests;
/// users may add custom markers for less common analytes.
/// </summary>
public class LabMarker : TrackedRecord
{
    /// <summary>Null only for shared built-in markers.</summary>
    public Guid? ProfileId { get; init; }

    /// <summary>
    /// Short code used to identify the marker.
    /// Examples: "E2", "T", "FSH", "LH", "PRL", "SHBG", "TSH", "HCT".
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// Human-readable display name.
    /// Examples: "Estradiol (E2)", "Total Testosterone", "Follicle-Stimulating Hormone (FSH)".
    /// </summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>The unit most commonly reported by laboratories for this marker.</summary>
    public Enums.LabUnit? DefaultUnit { get; set; }
    public string? CustomUnit { get; set; }

    /// <summary>Broad category this marker belongs to.</summary>
    public Enums.LabMarkerCategory Category { get; set; }

    /// <summary>
    /// <c>true</c> for markers shipped with the library;
    /// <c>false</c> for user-defined custom markers.
    /// </summary>
    public bool IsBuiltIn { get; set; }
}
