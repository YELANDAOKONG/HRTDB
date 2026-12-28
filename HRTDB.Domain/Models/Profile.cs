using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

/// <summary>
/// Identifies one person whose health records are stored in the dataset.
/// All dates and times stored here are calendar-only (no time component needed).
/// </summary>
public class Profile : TrackedRecord
{
    /// <summary>Display name chosen by the user.</summary>
    public string? DisplayName { get; set; }

    /// <summary>Date of birth (calendar date; no time zone ambiguity).</summary>
    public DateOnly? DateOfBirth { get; set; }

    /// <summary>Assigned gender at birth (AGAB).</summary>
    public BiologicalSex? Agab { get; set; }

    /// <summary>Direction of hormone replacement therapy.</summary>
    public HrtType? HrtType { get; set; }

    /// <summary>
    /// The date on which HRT was first started.
    /// <c>null</c> if not yet started or unknown.
    /// </summary>
    public DateOnly? HrtStartDate { get; set; }

    public decimal? Height { get; set; }

    public LengthUnit? HeightUnit { get; set; }

    public decimal? Weight { get; set; }

    public MassUnit? WeightUnit { get; set; }

    /// <summary>Optional free-text notes about this profile.</summary>
    public string? Notes { get; set; }
}
