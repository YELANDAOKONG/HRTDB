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
    public string? TimeZoneId { get; set; }

    public MedicationEventType EventType
    {
        get;
        set
        {
            field = value;
            StartType = value switch
            {
                MedicationEventType.PatchRemoved => MedicationEventType.PatchApplied,
                MedicationEventType.ImplantRemoved => MedicationEventType.ImplantInserted,
                _ => null
            };
        }
    }

    public MedicationEventType? StartType { get; private set; }

    /// <summary>Removal events reference the individual application or insertion.</summary>
    public Guid? StartEventId { get; set; }

    public string? AdministrationSite { get; set; }
    public decimal? GelAreaCm2 { get; set; }
    public decimal? GelWashAfterHours { get; set; }
    public decimal? SublingualDurationMinutes { get; set; }
    public decimal? PatchReleaseMcgPerDay { get; set; }
    public decimal? PlannedWearHours { get; set; }

    /// <summary>Mass of the administered compound before conversion to parent hormone.</summary>
    public decimal? CompoundMassMg { get; set; }
    public decimal? ActiveEquivalentMg { get; set; }

    public string? SourceApp { get; set; }
    public string? ExternalId { get; set; }

    // ── Dose ──────────────────────────────────────────────────────────────────
    public decimal? Dose { get; set; }
    public MedicationDoseUnit? DoseUnit { get; set; }
    public bool IsDoseEstimated { get; set; }

    /// <summary>Administration confirmed with no known quantity or unit.</summary>
    public bool IsDoseUnknown { get; set; }

    // ── Administration ────────────────────────────────────────────────────────
    public RouteOfAdministration Route { get; set; }
    public string? Notes { get; set; }

    // ── Navigation ────────────────────────────────────────────────────────────
    public MedicationLog? StartEvent { get; set; }
    public MedicationLog? RemovalEvent { get; set; }
    public Medication Medication { get; set; } = null!;
}
