namespace HRTDB.Entities.Entities;

/// <summary>EF Core entity mirroring <see cref="Domain.Models.LabReport"/>.</summary>
public class LabReport
{
    public Guid Id { get; set; }
    public DateOnly ReportDate { get; set; }
    public string? Laboratory { get; set; }
    public string? Notes { get; set; }

    // ── Navigation ────────────────────────────────────────────────────────────
    public ICollection<LabItem> Items { get; set; } = [];
}
