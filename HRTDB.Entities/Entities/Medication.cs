using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;

namespace HRTDB.Entities.Entities;

/// <summary>
/// EF Core entity mirroring <see cref="Domain.Models.Medication"/>.
/// <see cref="CommonRoutes"/> is stored as a JSON primitive collection.
/// <see cref="CompoundInfo"/> (including its <c>Ingredients</c>) is stored as a JSON column.
/// </summary>
public class Medication
{
    public Guid Id { get; set; }
    public string GenericName { get; set; } = string.Empty;
    public string? BrandName { get; set; }

    /// <summary>Stable substance identifier, independent of the product name.</summary>
    public string? SubstanceCode { get; set; }
    public string? DosageForm { get; set; }

    /// <summary>Compound mass per one unit of the preparation, e.g. mg per tablet or mL.</summary>
    public decimal? StrengthMg { get; set; }
    public MedicationDoseUnit? StrengthPerUnit { get; set; }
    public decimal? PatchReleaseMcgPerDay { get; set; }
    public MedicationCategory Category { get; set; }

    /// <summary>Stored as a JSON array of enum strings.</summary>
    public List<RouteOfAdministration> CommonRoutes { get; set; } = [];

    public bool IsCompounded { get; set; }

    /// <summary>Stored as a JSON column; <c>null</c> when <see cref="IsCompounded"/> is <c>false</c>.</summary>
    public CompoundInfo? CompoundInfo { get; set; }

    public string? Notes { get; set; }

    // ── Navigation ────────────────────────────────────────────────────────────
    public ICollection<MedicationLog> MedicationLogs { get; set; } = [];
}
