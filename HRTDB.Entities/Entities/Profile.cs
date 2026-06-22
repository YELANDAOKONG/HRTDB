using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;

namespace HRTDB.Entities.Entities;

/// <summary>EF Core entity mirroring <see cref="Domain.Models.Profile"/>.</summary>
public class Profile
{
    public Guid Id { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public DateOnly DateOfBirth { get; set; }
    public BiologicalSex Agab { get; set; }
    public HrtType HrtType { get; set; }
    public DateOnly? HrtStartDate { get; set; }
    public string? Notes { get; set; }
}
