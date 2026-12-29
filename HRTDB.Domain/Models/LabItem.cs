using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

/// <summary>
/// A single analyte measurement within a <see cref="LabReport"/>.
/// Use the reported text for qualitative or censored results.
/// </summary>
public class LabItem : TrackedRecord
{
    /// <summary>Identifies the report that contains this result.</summary>
    public Guid ReportId { get; set; }

    /// <summary>
    /// Reference to the <see cref="LabMarker"/> that identifies which analyte was measured.
    /// </summary>
    public Guid MarkerId { get; set; }

    // ── Raw result (always stored as-reported) ────────────────────────────────

    /// <summary>Numeric result value as reported by the laboratory.</summary>
    public decimal? Value { get; set; }

    /// <summary>Unit in which <see cref="Value"/> is expressed.</summary>
    public LabUnit? Unit { get; set; }

    /// <summary>Optional original line containing this result.</summary>
    public string? SourceLine { get; set; }

    /// <summary>Original result including any comparator or qualitative finding.</summary>
    public string? ReportedValue { get; set; }
    public string? ReportedUnit { get; set; }
    public string? ReferenceRangeText { get; set; }
    public string? AssayMethod { get; set; }
    public decimal? DetectionLimit { get; set; }
    public decimal? QuantificationLimit { get; set; }
    public CalibrationReview CalibrationReview { get; set; }
    public DateTimeOffset? ReviewedAt
    {
        get;
        set => field = value?.ToUniversalTime();
    }
    public string? ReviewNotes { get; set; }

    // ── Reference range ───────────────────────────────────────────────────────

    /// <summary>
    /// Lower bound of the laboratory's reference range for this analyte, in the same
    /// unit as <see cref="Value"/>. <c>null</c> if not provided on the report.
    /// </summary>
    public decimal? RefRangeLow { get; set; }

    /// <summary>
    /// Upper bound of the laboratory's reference range for this analyte, in the same
    /// unit as <see cref="Value"/>. <c>null</c> if not provided on the report.
    /// </summary>
    public decimal? RefRangeHigh { get; set; }

    /// <summary>
    /// Whether the laboratory flagged this result as outside the reference range.
    /// <c>null</c> means no flag was present on the report.
    /// </summary>
    public bool? IsAbnormal { get; set; }

    /// <summary>Optional free-text notes for this specific result.</summary>
    public string? Notes { get; set; }
}
