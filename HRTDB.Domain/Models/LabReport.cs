namespace HRTDB.Domain.Models;

/// <summary>
/// Represents a single laboratory report (e.g., a blood test result sheet).
/// Each report contains one or more <see cref="LabItem"/> measurements.
/// </summary>
public class LabReport
{
    /// <summary>Unique identifier for this report.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>UTC calendar date on which the sample was collected or the report was issued.</summary>
    public DateOnly ReportDate { get; set; }

    /// <summary>Name of the laboratory or clinic that issued this report (optional).</summary>
    public string? Laboratory { get; set; }

    /// <summary>Optional free-text notes about this report.</summary>
    public string? Notes { get; set; }

    /// <summary>Individual analyte results contained in this report.</summary>
    public List<LabItem> Items { get; set; } = [];
}
