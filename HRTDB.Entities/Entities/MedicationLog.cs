using HRTDB.Domain.Enums;

namespace HRTDB.Entities.Entities;

/// <summary>EF Core entity mirroring <see cref="Domain.Models.MedicationLog"/>.</summary>
public class MedicationLog
{
    public Guid Id { get; set; }

    /// <summary>Foreign key to <see cref="Medication"/>.</summary>
    public Guid MedicationId { get; set; }

    // ── Timestamp ─────────────────────────────────────────────────────────────
    public DateOnly Date { get; set; }
    public TimeOnly? Time { get; set; }
    public bool IsTimestampEstimated { get; set; }

    // ── Dose ──────────────────────────────────────────────────────────────────
    public decimal Dose { get; set; }
    public MedicationDoseUnit DoseUnit { get; set; }
    public bool IsDoseEstimated { get; set; }

    // ── Administration ────────────────────────────────────────────────────────
    public RouteOfAdministration Route { get; set; }
    public string? Notes { get; set; }

    // ── Navigation ────────────────────────────────────────────────────────────
    public Medication Medication { get; set; } = null!;
}
