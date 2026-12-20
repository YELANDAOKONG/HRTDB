namespace HRTDB.Entities.Entities;

/// <summary>EF Core entity mirroring <see cref="Domain.Models.LabReport"/>.</summary>
public class LabReport : HRTDB.Domain.Models.TrackedRecord
{
    public DateOnly CollectionDate { get; set; }
    public TimeOnly? CollectionTime { get; set; }
    public string? TimeZoneId { get; set; }
    public DateOnly? ReportDate { get; set; }
    public TimeOnly? ReportTime { get; set; }
    public string? Specimen { get; set; }
    public string? SourceApp { get; set; }
    public string? ExternalId { get; set; }
    public string? Laboratory { get; set; }
    public string? Notes { get; set; }

    // ── Navigation ────────────────────────────────────────────────────────────
    public ICollection<LabItem> Items { get; set; } = [];
}
