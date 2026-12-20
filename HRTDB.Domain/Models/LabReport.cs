namespace HRTDB.Domain.Models;

/// <summary>
/// Represents a single laboratory report (e.g., a blood test result sheet).
/// Each report contains one or more <see cref="LabItem"/> measurements.
/// </summary>
public class LabReport
{
    /// <summary>Unique identifier for this report.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>UTC sample collection date. Times are UTC when known.</summary>
    public DateOnly CollectionDate { get; set; }
    public TimeOnly? CollectionTime { get; set; }
    public string? TimeZoneId { get; set; }
    public DateOnly? ReportDate { get; set; }
    public TimeOnly? ReportTime { get; set; }
    public string? Specimen { get; set; }
    public string? SourceApp { get; set; }
    public string? ExternalId { get; set; }

    /// <summary>Name of the laboratory or clinic that issued this report (optional).</summary>
    public string? Laboratory { get; set; }

    /// <summary>Optional free-text notes about this report.</summary>
    public string? Notes { get; set; }

    /// <summary>Individual analyte results contained in this report.</summary>
    public List<LabItem> Items { get; set; } = [];
}
