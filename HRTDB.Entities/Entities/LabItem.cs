using HRTDB.Domain.Enums;

namespace HRTDB.Entities.Entities;

/// <summary>EF Core entity mirroring <see cref="Domain.Models.LabItem"/>.</summary>
public class LabItem
{
    public Guid Id { get; set; }

    /// <summary>Foreign key to <see cref="LabReport"/>.</summary>
    public Guid ReportId { get; set; }

    /// <summary>Foreign key to <see cref="LabMarker"/>.</summary>
    public Guid MarkerId { get; set; }

    // ── Result ────────────────────────────────────────────────────────────────
    public decimal? Value { get; set; }
    public LabUnit? Unit { get; set; }

    /// <summary>Original result including any comparator or qualitative finding.</summary>
    public string? ReportedValue { get; set; }
    public string? ReportedUnit { get; set; }
    public string? ReferenceRangeText { get; set; }
    public string? AssayMethod { get; set; }
    public bool ExcludeFromCalibration { get; set; }

    // ── Reference range ───────────────────────────────────────────────────────
    public decimal? RefRangeLow { get; set; }
    public decimal? RefRangeHigh { get; set; }
    public bool? IsAbnormal { get; set; }

    public string? Notes { get; set; }

    // ── Navigation ────────────────────────────────────────────────────────────
    public LabReport Report { get; set; } = null!;
    public LabMarker Marker { get; set; } = null!;
}
