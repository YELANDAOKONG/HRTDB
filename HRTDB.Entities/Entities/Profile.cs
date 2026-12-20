using HRTDB.Domain.Enums;

namespace HRTDB.Entities.Entities;

/// <summary>EF Core entity mirroring <see cref="Domain.Models.Profile"/>.</summary>
public class Profile : HRTDB.Domain.Models.TrackedRecord
{
    public string DisplayName { get; set; } = string.Empty;
    public DateOnly DateOfBirth { get; set; }
    public BiologicalSex Agab { get; set; }
    public HrtType HrtType { get; set; }
    public DateOnly? HrtStartDate { get; set; }
    public string? Notes { get; set; }
}
