using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

/// <summary>
/// Represents a single laboratory report (e.g., a blood test result sheet).
/// Each report contains one or more <see cref="LabItem"/> measurements.
/// </summary>
public class LabReport : TrackedRecord
{
    public Guid ProfileId { get; init; }

    /// <summary>Sample collection date; use the UTC date when the time is known.</summary>
    public DateOnly CollectionDate { get; set; }
    /// <summary>UTC sample collection time, or null when only the date is known.</summary>
    public TimeOnly? CollectionTime { get; set; }
    /// <summary>Report issue date; use the UTC date when the time is known.</summary>
    public DateOnly? ReportDate { get; set; }
    /// <summary>UTC report issue time, or null when no time was recorded.</summary>
    public TimeOnly? ReportTime { get; set; }
    public string? Specimen { get; set; }
    public RecordSourceKind? SourceKind { get; set; }
    public string? OtherSource { get; set; }
    public bool HasValidSource() => (SourceKind is null || Enum.IsDefined(SourceKind.Value)) &&
        (SourceKind == RecordSourceKind.Other ? !string.IsNullOrWhiteSpace(OtherSource) : OtherSource is null);

    public string? Location { get; set; }
    public string? AssayMethod { get; set; }
    public string? SourceText { get; set; }
    public string? SourceApp { get; set; }
    public string? ExternalId { get; set; }

    /// <summary>Name of the laboratory or clinic that issued this report (optional).</summary>
    public string? Laboratory { get; set; }

    /// <summary>Optional free-text notes about this report.</summary>
    public string? Notes { get; set; }

    /// <summary>Individual analyte results contained in this report.</summary>
    public List<LabItem> Items { get; set; } = [];
}
