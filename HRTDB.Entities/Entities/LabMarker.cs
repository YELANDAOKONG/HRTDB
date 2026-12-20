using HRTDB.Domain.Enums;

namespace HRTDB.Entities.Entities;

/// <summary>EF Core entity mirroring <see cref="Domain.Models.LabMarker"/>.</summary>
public class LabMarker : HRTDB.Domain.Models.TrackedRecord
{
    public string Code { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public LabUnit? DefaultUnit { get; set; }
    public string? CustomUnit { get; set; }
    public LabMarkerCategory Category { get; set; }
    public bool IsBuiltIn { get; set; }

    // ── Navigation ────────────────────────────────────────────────────────────
    public ICollection<LabItem> LabItems { get; set; } = [];
}
