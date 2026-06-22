using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

/// <summary>
/// Represents the single user profile for the HRTDB database.
/// All dates and times stored here are calendar-only (no time component needed).
/// </summary>
public class Profile
{
    /// <summary>Unique identifier for this profile.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Display name chosen by the user.</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Date of birth (calendar date; no time zone ambiguity).</summary>
    public DateOnly DateOfBirth { get; set; }

    /// <summary>Assigned gender at birth (AGAB).</summary>
    public BiologicalSex Agab { get; set; }

    /// <summary>Direction of hormone replacement therapy.</summary>
    public HrtType HrtType { get; set; }

    /// <summary>
    /// The date on which HRT was first started.
    /// <c>null</c> if not yet started or unknown.
    /// </summary>
    public DateOnly? HrtStartDate { get; set; }

    /// <summary>Optional free-text notes about this profile.</summary>
    public string? Notes { get; set; }
}
